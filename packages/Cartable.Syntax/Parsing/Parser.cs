using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using Cartable.Syntax.Green;
using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax;

/// <summary>
/// Builds the green tree of a file from its tokens after layout, by recursive descent over grammar.ebnf. It never
/// stops at an error: a missing token is created empty and reported, and a token that fits nowhere is reported and
/// kept in the trivia of the next one, so the tree always holds the whole source.
/// </summary>
internal sealed partial class Parser
{
    readonly ImmutableArray<GreenToken> tokens;
    readonly int[] starts; // where each token's full text starts in the source
    readonly List<Diagnostic> diagnostics = [];
    readonly List<GreenTrivia> skipped = []; // skipped tokens, waiting for the next token to carry them
    int index;

    // Grammar note 2: in the condition of a conditional, the first `else` at its level is the conditional's.
    bool elseEndsExpression;

    // Inside brackets, a lambda may end its line with `=>` and take a block.
    bool inBrackets;

    // `for` and a variable declare names, so `ok` and `d: Dog` are no patterns there.
    bool declaringNames;

    // In a map key, a slice bound and a text hole, a `:` after a pattern is the bracket's, not a type's.
    bool colonEndsPattern;

    // In an interface, a function without a body is a required method.
    bool inInterface;

    // In a class, a struct or a record, what looks like a variant with a block is a constructor of another language.
    bool inConstructed;

    // Statements at the top of a file, or in a type, are reported once per run of lines: the error, at the first, counts
    // them and marks the last as its second place once the run ends (CloseStrayRun).
    bool inStrayRun;
    int strayError = -1;
    int strayCount;
    TextSpan strayLast;
    MessageArgument strayWhere;

    // The `namespace` lines of C# whose `}` is still to come: the `}` alone on its line is skipped with them.
    int namespaces;

    // The name of the last parameter written type first that an error already covers (ParseParameter).
    int foreignParametersEnd = -1;

    // Inside the body of a type or of an extension, rather than at the top of a file.
    bool inType;

    // Constructs inside one another, at most MaxDepth (spec 1): a block counts one level, and an expression, a type or a
    // pattern one more than what holds it, as brackets, a text hole or an operator that nests on its right. Deeper,
    // each construct is skipped and the first one reported, so that no file overflows the stack of the parser or of a
    // walk of its tree. A stack that runs short first, on a thread smaller than the main one, gives the same error.
    const int MaxDepth = 128;
    int depth;
    bool nestingReported;

    // Where the lexer and the layout found errors, in order: a line with one needs no second error from the parser.
    readonly int[] earlierErrors;

    Parser(ImmutableArray<GreenToken> tokens, int[] earlierErrors)
    {
        this.tokens = tokens;
        this.earlierErrors = earlierErrors;
        starts = new int[tokens.Length];
        for (var i = 1; i < tokens.Length; i++)
            starts[i] = starts[i - 1] + tokens[i - 1].FullWidth;
    }

    /// <param name="tokens">The tokens of the layout.</param>
    /// <param name="earlierErrors">Where the lexer and the layout found errors, in order.</param>
    public static (GreenNode Root, ImmutableArray<Diagnostic> Diagnostics) Parse(
        ImmutableArray<GreenToken> tokens,
        int[]? earlierErrors = null
    )
    {
        var parser = new Parser(tokens, earlierErrors ?? []);
        var root = parser.ParseCompilationUnit();
        return (root, [.. parser.diagnostics]);
    }

    GreenToken Current => tokens[index];

    SyntaxKind CurrentKind => tokens[index].Kind;

    SyntaxKind Peek(int offset) => TokenAt(index + offset).Kind;

    GreenToken TokenAt(int i) => tokens[Math.Min(i, tokens.Length - 1)];

    // The end of the file is eaten once, by the compilation unit; until then the parser stays on it.
    GreenToken Eat()
    {
        var token = tokens[index];
        if (token.Kind != EndOfFileToken)
            index++;
        if (skipped.Count == 0)
            return token;
        var carrier = new GreenToken(token.Kind, token.Text, [.. skipped, .. token.LeadingTrivia], token.TrailingTrivia);
        skipped.Clear();
        return carrier;
    }

    GreenToken? Accept(SyntaxKind kind) => CurrentKind == kind ? Eat() : null;

    GreenToken Expect(SyntaxKind kind) =>
        Expect(
            kind,
            DiagnosticCatalog.UnexpectedToken,
            MessageId.ExpectedToken,
            Describe("expected", kind),
            Describe("found", Current)
        );

    // A token the grammar requires here: when it is missing, it is created empty and reported where it belongs.
    GreenToken Expect(
        SyntaxKind kind,
        DiagnosticDescriptor code,
        MessageId message,
        params ReadOnlySpan<MessageArgument> arguments
    )
    {
        if (CurrentKind == kind)
            return Eat();
        Report(code, new TextSpan(PreviousEnd(), 0), message, arguments);
        return Missing(kind);
    }

    // `is` gives a name its value, `=` changes it: an `=` in place of `is` is reported once, under the rule of
    // declarations, then read as `is`, so that the value after it is still read. The caller fills in the declaration as
    // Race writes it once the value is read (FillDeclaration).
    GreenToken ExpectIs(out int reported)
    {
        reported = -1;
        if (CurrentKind != EqualsToken)
            return Expect(IsKeyword);
        reported = ReportFirst(DiagnosticCatalog.InvalidDeclaration, CurrentSpan, MessageId.DeclareWithEquals);
        Skip();
        return Missing(IsKeyword);
    }

    // The declaration as Race writes it, `head is value`, for an error reported before its value was read.
    void FillDeclaration(int reported, string head, GreenNode value, int errors, int? until = null)
    {
        if (reported >= 0)
            Fill(reported, ("head", head), ("value", Quoted(value, errors, until: until)));
    }

    // The name Race gives a type that C#, Java, Python or TypeScript writes another way: `string` is `text`.
    static string RaceType(string word) =>
        word switch
        {
            "string" or "String" or "str" => "text",
            "double" or "Double" or "number" => "float",
            "boolean" or "Boolean" => "bool",
            "Integer" => "int",
            "long" or "Long" => "i64",
            "short" => "i16",
            "byte" => "u8",
            "sbyte" => "i8",
            "ushort" => "u16",
            "uint" => "u32",
            "ulong" => "u64",
            _ => word,
        };

    // A word that names a type in C, C# or Java before a name: a type of Race, a word that RaceType renames, or a name
    // that starts with an upper-case letter, as types do.
    bool TypeLike(int at) =>
        SyntaxFacts.IsPredefinedType(TokenAt(at).Kind)
        || TokenAt(at) is { Kind: IdentifierToken, Text: var word }
            && (char.IsUpper(word[0]) || RaceType(word) != word || InferredType(word) || word == "void");

    // A word of C, C# or Java that stands for a type the compiler infers: Race writes nothing in its place.
    static bool InferredType(string word) => word is "auto" or "var" or "dynamic";

    // A type written before a name, as C, C# and Java do, from `at`: a type word, its `<...>`, its `[]` and a `?`.
    // Returns where the name stands after it, or null when no name follows such a type.
    int? TypeBeforeName(int at)
    {
        if (!TypeLike(at))
            return null;
        var end = at + 1;
        for (var depth = 0; TokenAt(end).Kind == LessThanToken || depth > 0; end++)
            if (TokenAt(end).Kind == LessThanToken)
                depth++;
            else if (TokenAt(end).Kind == GreaterThanToken)
                depth--;
            else if (
                TokenAt(end).Kind
                    is not (IdentifierToken or CommaToken or DotToken or OpenBracketToken or CloseBracketToken or QuestionToken)
                && !TypeLike(end)
            )
                return null;
        while (TokenAt(end).Kind == OpenBracketToken && TokenAt(end + 1).Kind == CloseBracketToken)
            end += 2;
        if (TokenAt(end).Kind == QuestionToken)
            end++;
        return TokenAt(end).Kind == IdentifierToken ? end : null;
    }

    // The tokens of a type of another language as Race writes them, each word through RaceType: `string[]` is `text[]`.
    string ForeignType(int from, int to) =>
        string.Concat(
            Enumerable.Range(from, to - from).Select(at => TokenAt(at).Kind == CommaToken ? ", " : RaceType(TokenAt(at).Text))
        );

    // The modifiers of a declaration as they start a help, `public static `, or nothing.
    static string Words(GreenNode? modifiers) => modifiers is null ? "" : Text(modifiers) + " ";

    // The rest of a line that cannot be read, already reported: skipped, up to and including its line break. The blocks
    // of its lambdas are part of the line.
    GreenToken SkipRestOfLine()
    {
        SkipToLineEnd();
        return Expect(NewLineToken);
    }

    void SkipToLineEnd()
    {
        while (CurrentKind is not (NewLineToken or DedentToken or EndOfFileToken))
        {
            var arrow = CurrentKind == FatArrowToken;
            Skip();
            if (!arrow || CurrentKind != NewLineToken || Peek(1) != IndentToken)
                continue;
            Skip();
            SkipBlock();
        }
    }

    // The indented block of a line that could not be read, if any: skipped too, since the error is on the line.
    void SkipBlock()
    {
        if (CurrentKind != IndentToken)
            return;
        var depth = 0;
        do
        {
            if (CurrentKind == IndentToken)
                depth++;
            else if (CurrentKind == DedentToken)
                depth--;
            Skip();
        } while (depth > 0 && CurrentKind != EndOfFileToken);
    }

    void SkipParenthesized()
    {
        var depth = 0;
        do
        {
            if (CurrentKind == OpenParenToken)
                depth++;
            else if (CurrentKind == CloseParenToken)
                depth--;
            Skip();
        } while (depth > 0 && CurrentKind is not (NewLineToken or EndOfFileToken));
    }

    // One construct deeper, up to the end of the `using` that holds the result.
    Nesting Nest()
    {
        depth++;
        return new(this);
    }

    bool TooDeep => depth > MaxDepth || !RuntimeHelpers.TryEnsureSufficientExecutionStack();

    readonly ref struct Nesting(Parser parser)
    {
        public void Dispose() => parser.depth--;
    }

    // The operand of an operator that nests on its right, as after `not` or `**`.
    GreenNode ParseDeeper(Func<GreenNode> parse)
    {
        using var nesting = Nest();
        return TooDeep ? SkipNested(GreenFactory.NameExpression(Missing(IdentifierToken))) : parse();
    }

    // A construct nested too deep, which `missing` replaces: skipped up to the end of its line or to the bracket that
    // closes the one around it, the blocks of its lambdas included. In a type `<` and `>` are brackets too, a pattern
    // ends before its `=>`, and a map key, a slice bound or a text hole before its `:`.
    GreenNode SkipNested(GreenNode missing, bool type = false, bool pattern = false)
    {
        ReportNesting(CurrentSpan);
        for (var level = 0; CurrentKind is not (NewLineToken or DedentToken or EndOfFileToken); )
        {
            level += CurrentKind switch
            {
                OpenParenToken or OpenBracketToken or OpenBraceToken => 1,
                LessThanToken when type => 1,
                CloseParenToken or CloseBracketToken or CloseBraceToken => -1,
                GreaterThanToken when type => -1,
                _ => 0,
            };
            if (
                level < 0
                || level == 0 && (pattern && CurrentKind == FatArrowToken || colonEndsPattern && CurrentKind == ColonToken)
            )
                break;
            var arrow = CurrentKind == FatArrowToken;
            Skip();
            if (arrow && CurrentKind == NewLineToken && Peek(1) == IndentToken)
            {
                Skip();
                SkipBlock();
            }
        }
        return missing;
    }

    // The first construct nested too deep explains the others.
    void ReportNesting(TextSpan span)
    {
        if (!nestingReported)
            Report(
                DiagnosticCatalog.NestingTooDeep,
                span,
                MessageId.NestingTooDeep,
                ("depth", MaxDepth.ToString(CultureInfo.InvariantCulture))
            );
        nestingReported = true;
    }

    // The current token and the next one touch, with no space between them.
    bool AtAdjacent() => Current.TrailingTrivia.IsEmpty && TokenAt(index + 1).LeadingTrivia.IsEmpty;

    // `&&` or `||`: the symbol twice, touching.
    bool AtDoubled(SyntaxKind kind) => CurrentKind == kind && Peek(1) == kind && AtAdjacent();

    // The source of a node, to quote it in a message, without the trivia around it: comments, or the tokens skipped.
    static string Text(GreenElement element)
    {
        var (first, last) = (element, element);
        while (first is GreenNode node)
            first = Children(node).First();
        while (last is GreenNode node)
            last = Children(node).Last();
        var trailing = ((GreenToken)last).TrailingTrivia.Sum(trivia => trivia.Text.Length);
        return element.ToFullString()[((GreenToken)first).LeadingWidth..^trailing].Trim();

        static IEnumerable<GreenElement> Children(GreenNode node) =>
            Enumerable.Range(0, node.SlotCount).Select(node.GetSlot).OfType<GreenElement>();
    }

    // The source of the tokens from one index to another, without the trivia before the first one and after the last.
    string Source(int from, int to)
    {
        var source = new System.Text.StringBuilder();
        for (var i = from; i < to; i++)
        {
            if (i > from)
                source.AppendJoin("", tokens[i].LeadingTrivia.Select(trivia => trivia.Text));
            source.Append(tokens[i].Text);
            if (i < to - 1)
                source.AppendJoin("", tokens[i].TrailingTrivia.Select(trivia => trivia.Text));
        }
        return source.ToString();
    }

    // The line that the current token ends has an error already, from the parser or from an earlier phase, between its
    // first token and this one.
    bool LineHasError()
    {
        var first = index;
        while (first > 0 && tokens[first - 1].Kind is not (NewLineToken or IndentToken or DedentToken))
            first--;
        var (from, to) = (SpanOf(first).Start, CurrentSpan.Start);
        for (var i = diagnostics.Count - 1; i >= 0 && i >= diagnostics.Count - 8; i--)
            if (diagnostics[i].Span.Start >= from && diagnostics[i].Span.Start <= to)
                return true;
        var at = Array.BinarySearch(earlierErrors, from);
        if (at < 0)
            at = ~at;
        return at < earlierErrors.Length && earlierErrors[at] <= to;
    }

    // A node quoted in a help, which fits on one line: its source when it is short, else `...`.
    static string Shown(GreenNode node) => Text(node) is { Length: > 0 and <= 40 } text && !text.Contains('\n') ? text : "...";

    // The user's code quoted in a help, which never shows code Race refuses: shown when it was read without an error
    // since `errors` and lacks no token, else `...`. A value is shown when short (Shown); the operands of a conversion
    // or a chain whole, on one line.
    string Quoted(GreenNode node, int errors, bool whole = false, int? until = null) =>
        (until ?? diagnostics.Count) != errors || Unquotable(node) ? "..."
        : whole ? Text(node)
        : Shown(node);

    // Code quoted from the source in a help, before the parser read it: shown when it is short, on one line, without a
    // comment, and reads as a value of Race on its own, else `...`.
    static string QuotedExpression(string code) =>
        code.Length is > 0 and <= 40
        && code.IndexOfAny(['\n', '\r']) < 0
        && !code.Contains("//", StringComparison.Ordinal)
        && SyntaxTree.Parse($"const X is {code}\n").Diagnostics.IsEmpty
            ? code
            : "...";

    // A node that a help cannot quote: it lacks a token the parser or the layout created empty, such as a `)` left
    // open, or holds a comment between two tokens, which, pasted on one line, would swallow the rest. A long chain of
    // operators nests deep, so the walk keeps its own stack; it meets the tokens in their order.
    static bool Unquotable(GreenNode node)
    {
        var pending = new Stack<GreenElement>([node]);
        GreenToken? previous = null;
        while (pending.TryPop(out var element))
        {
            if (element is GreenToken token)
            {
                if (token.Text.Length == 0 && token.Kind is not (NewLineToken or IndentToken or DedentToken))
                    return true;
                if (previous is not null && (previous.TrailingTrivia.Any(IsComment) || token.LeadingTrivia.Any(IsComment)))
                    return true;
                previous = token;
            }
            else if (element is GreenNode inner)
                for (var i = inner.SlotCount - 1; i >= 0; i--)
                    if (inner.GetSlot(i) is { } slot)
                        pending.Push(slot);
        }
        return false;
    }

    static bool IsComment(GreenTrivia trivia) => trivia.Kind is CommentTrivia or DocCommentTrivia or ModuleDocCommentTrivia;

    // A name. A keyword in its place is reported, then read as the name, so that it is one error.
    GreenToken ExpectName()
    {
        // Where only a name can stand, `lambda` is one too: `x.lambda(1)`.
        if (!AtKeywordName() && CurrentKind != LambdaKeyword)
            return Expect(IdentifierToken);
        var message = CurrentKind >= AsyncKeyword ? MessageId.ReservedWord : MessageId.KeywordName;
        Report(DiagnosticCatalog.InvalidName, CurrentSpan, message, ("word", Current.Text));
        var token = Eat();
        return new GreenToken(IdentifierToken, token.Text, token.LeadingTrivia, token.TrailingTrivia);
    }

    // A keyword that stands for a name, as in `class is 3`. Not one that goes on after a name left out, as in
    // `class implements Pet` or `for in xs`, nor one that starts a block or a value of another language: `try:`.
    bool AtKeywordName(int offset = 0) =>
        SyntaxFacts.IsKeyword(Peek(offset))
        && Peek(offset)
            is not (
                IsKeyword
                or AsKeyword
                or InKeyword
                or IfKeyword
                or ElseKeyword
                or AndKeyword
                or OrKeyword
                or XorKeyword
                or NotKeyword
                or TryKeyword
            )
        && !(Peek(offset) == LambdaKeyword && Peek(offset + 1) is IdentifierToken or OpenParenToken or FatArrowToken)
        && !(Peek(offset) is ExtendsKeyword or ImplementsKeyword && Peek(offset + 1) == IdentifierToken);

    // A name, or a keyword in its place, which ExpectName reports.
    bool AtName(int offset = 0) => Peek(offset) == IdentifierToken || AtKeywordName(offset);

    // A token that may start a type: after `name:`, or after `extend`.
    static bool StartsType(SyntaxKind kind) =>
        kind is IdentifierToken or OpenParenToken or FnKeyword
        || SyntaxFacts.IsPredefinedType(kind)
        || SyntaxFacts.IsFormerName(kind);

    // A statement or a declaration ends with its line: what is left on it is reported once and skipped. So are the arms
    // of a `match` where none can stand, `x else return match y`, but not the block of a header.
    GreenToken ExpectNewLine(bool header = false)
    {
        if (CurrentKind is not (NewLineToken or EndOfFileToken))
        {
            // A field, a variant or an arm of Rust or JavaScript, `city: String,`: the `,` alone, one rule for all.
            if (CurrentKind == CommaToken && Peek(1) is NewLineToken or EndOfFileToken)
                Report(DiagnosticCatalog.UnexpectedToken, CurrentSpan, MessageId.LineEndComma);
            else
                Report(DiagnosticCatalog.UnexpectedToken, CurrentSpan, MessageId.LineShouldEnd, Describe("found", Current));
            return CurrentKind == MatchKeyword && !header ? SkipLineAndBlock() : SkipRestOfLine();
        }
        return Expect(NewLineToken);
    }

    // `>` directly followed by `kind`, with nothing between them: the parser joins them into `>>` or `>>=`.
    bool AtJoined(SyntaxKind kind) => CurrentKind == GreaterThanToken && Peek(1) == kind && AtAdjacent();

    GreenToken EatJoined(SyntaxKind kind)
    {
        var first = Eat();
        var second = Eat();
        return new GreenToken(kind, first.Text + second.Text, first.LeadingTrivia, second.TrailingTrivia);
    }

    static GreenToken Missing(SyntaxKind kind) => new(kind, "", [], []);

    // Moves the current token into the trivia of the next token eaten, so that the tree keeps every character.
    void Skip()
    {
        var token = tokens[index];
        if (token.Kind == EndOfFileToken)
            return;
        skipped.AddRange(token.LeadingTrivia);
        if (token.Text.Length > 0)
            skipped.Add(new GreenTrivia(SkippedTokensTrivia, token.Text));
        skipped.AddRange(token.TrailingTrivia);
        index++;
    }

    // A token without text, such as the end of a line, is shown where the text before it ends.
    TextSpan CurrentSpan => Current.Text.Length == 0 ? new TextSpan(PreviousEnd(), 0) : SpanOf(index);

    TextSpan SpanOf(int i)
    {
        var token = tokens[Math.Min(i, tokens.Length - 1)];
        return new TextSpan(starts[Math.Min(i, tokens.Length - 1)] + token.LeadingWidth, token.Text.Length);
    }

    // Where a missing token goes: right after the last token that has text.
    int PreviousEnd()
    {
        for (var i = index - 1; i >= 0; i--)
            if (tokens[i].Text.Length > 0)
                return SpanOf(i).End;
        return 0;
    }

    // One error per place: the first one explains the others.
    void Report(DiagnosticDescriptor code, TextSpan span, MessageId message, params ReadOnlySpan<MessageArgument> arguments)
    {
        if (diagnostics is [.., var last] && last.Span.Start == span.Start)
            return;
        diagnostics.Add(new Diagnostic(code, message, [.. arguments], span));
    }

    // An error that claims its place before what it quotes is read, so that nothing read meanwhile takes the place:
    // reported now, its arguments given by Fill once they are known. -1 when an error is at its place already.
    int ReportFirst(DiagnosticDescriptor code, TextSpan span, MessageId message)
    {
        var count = diagnostics.Count;
        Report(code, span, message);
        return diagnostics.Count > count ? count : -1;
    }

    void Fill(int reported, params ReadOnlySpan<MessageArgument> arguments)
    {
        if (reported >= 0)
            diagnostics[reported] = diagnostics[reported] with { Arguments = [.. arguments] };
    }

    // A token as a message shows it: its text in backticks, or a phrase for a token without text of its own.
    static MessageArgument Describe(string name, GreenToken token) =>
        token.Text.Length > 0 && token.Kind != StringStartToken ? (name, $"`{token.Text}`") : Describe(name, token.Kind);

    static MessageArgument Describe(string name, SyntaxKind kind) =>
        kind switch
        {
            NewLineToken => MessageArgument.Of(name, MessageId.PhraseEndOfLine),
            IndentToken => MessageArgument.Of(name, MessageId.PhraseIndentedBlock),
            DedentToken => MessageArgument.Of(name, MessageId.PhraseEndOfBlock),
            EndOfFileToken => MessageArgument.Of(name, MessageId.PhraseEndOfFile),
            IdentifierToken => MessageArgument.Of(name, MessageId.PhraseName),
            StringStartToken => MessageArgument.Of(name, MessageId.PhraseText),
            StringEndToken => MessageArgument.Of(name, MessageId.PhraseEndOfText),
            IntLiteralToken or FloatLiteralToken => MessageArgument.Of(name, MessageId.PhraseNumber),
            _ => (name, $"`{SyntaxFacts.GetText(kind)}`"),
        };
}
