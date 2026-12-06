using System.Collections.Immutable;
using Cartable.Syntax.Green;
using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax;

/// <summary>
/// Adds the NEWLINE, INDENT and DEDENT tokens of spec 3.3 to lexed tokens, from the line breaks in their trivia, and
/// checks indentation. Inside brackets and before a line that starts with ".", "|>", "||>" or "|*>",
/// line breaks are ignored (spec 3.4), but for the block of a lambda whose "=>" ends its line. The added
/// tokens are empty, so the tokens still give back their source.
/// </summary>
internal static class Layout
{
    // Commented: a `//` comment after it took a closer into its text, as `7 // 2)` does.
    readonly record struct OpenBracket(GreenToken Token, int Position, int Line, int LineIndentation, bool Commented = false);

    // The block of a lambda inside brackets. Its lines are deeper than Base; the rest is what was open around it: the
    // brackets, the levels of indentation and the logical line that goes on after the block.
    readonly record struct LambdaBlock(int Base, int Brackets, int Levels, int LineIndentation);

    public static (ImmutableArray<GreenToken> Tokens, ImmutableArray<Diagnostic> Diagnostics) Apply(
        ImmutableArray<GreenToken> tokens
    )
    {
        var output = ImmutableArray.CreateBuilder<GreenToken>(tokens.Length + tokens.Length / 4);
        var diagnostics = ImmutableArray.CreateBuilder<Diagnostic>();
        var indents = new Stack<int>([0]);
        var brackets = new List<OpenBracket>();
        var lineFirst = 0; // the first token of the current line
        // Where the brackets of each kind, `(`, `[` and `{`, are open in `brackets`: the match of a closer at once.
        Stack<int>[] opened = [new(), new(), new()];
        var blocks = new Stack<LambdaBlock>();
        var lineOpen = false; // tokens were added since the last NEWLINE
        var lineIndentation = 0; // of the first line of the current logical line
        var physicalIndentation = 0; // of the current line
        var line = 0;
        var brokenTextLine = -1; // a line whose text the lexer found without its closing quote
        var position = 0;
        var previousEnd = 0; // of the text of the token before

        for (var i = 0; i < tokens.Length; i++)
        {
            var token = tokens[i];
            var start = position + token.LeadingWidth;
            position += token.FullWidth;

            if (token.Kind == EndOfFileToken)
            {
                CloseBrokenText();
                while (blocks.Count > 0)
                    EndBlock();
                CloseBrackets(0, null);
                if (lineOpen)
                    Add(NewLineToken);
                for (; indents.Count > 1; indents.Pop())
                    Add(DedentToken);
                output.Add(token);
                break;
            }

            if (i == 0 || StartsLine(tokens[i - 1], token))
            {
                line++;
                lineFirst = i;
                CloseBrokenText();

                var indentation = Indentation(token);
                var width = indentation.Length;
                if (indentation.Contains('\t'))
                    Report(DiagnosticCatalog.InvalidIndentation, start - width, width, MessageId.TabIndentation);

                // Inside brackets, the line after a "=>" starts the block of a lambda. A line that is not deeper is read as
                // its block too, with one error, unless it goes on with the bracket: the parser then reports the block.
                var blockBase = Math.Max(physicalIndentation, indents.Peek());
                var startsBlock =
                    brackets.Count > Outside()
                    && tokens[i - 1].Kind == FatArrowToken
                    && token.Kind != CommaToken
                    && !IsCloser(token.Kind)
                    && (width > blockBase || width >= indents.Peek() && !HasComma(tokens, i));

                if (
                    !startsBlock
                    && brackets.Count > Outside()
                    && StartsStatement(tokens, i)
                    && width <= brackets[Outside()].LineIndentation
                )
                    CloseBrackets(Outside(), new TextSpan(start, token.Text.Length));

                // A block ends at the first line that is no deeper than the line of its "=>", or that starts with a comma.
                // The line goes on inside the bracket around the block, unless it is no deeper than the line that opened
                // it and has no comma: the bracket was never closed. A closing bracket ends the block below, wherever it
                // stands.
                while (
                    blocks.TryPeek(out var block)
                    && brackets.Count == block.Brackets
                    && !IsCloser(token.Kind)
                    && (width <= block.Base || token.Kind == CommaToken)
                )
                {
                    EndBlock();
                    if (token.Kind != CommaToken && width <= brackets[Outside()].LineIndentation)
                        CloseBrackets(Outside(), new TextSpan(start, token.Text.Length));
                }

                if (startsBlock)
                {
                    if (width <= blockBase)
                        Report(DiagnosticCatalog.InvalidBlock, previousEnd, 0, MessageId.ExpectedBlock);
                    blockBase = Math.Min(blockBase, width - 1);
                    blocks.Push(new LambdaBlock(blockBase, brackets.Count, indents.Count, lineIndentation));
                    Add(NewLineToken);
                    indents.Push(width);
                    Add(IndentToken);
                    lineIndentation = width;
                }
                else if (brackets.Count == Outside() && IsContinuation(token.Kind) && lineOpen)
                {
                    if (width <= lineIndentation)
                        Report(
                            DiagnosticCatalog.InvalidIndentation,
                            start,
                            token.Text.Length,
                            MessageId.ContinuationIndentation,
                            ("token", token.Text)
                        );
                }
                else if (brackets.Count == Outside() && !EndsBlock(token.Kind))
                {
                    if (lineOpen)
                        Add(NewLineToken);
                    if (width > indents.Peek())
                    {
                        indents.Push(width);
                        Add(IndentToken);
                    }
                    while (width < indents.Peek())
                    {
                        var inner = indents.Pop();
                        // Between two levels: the line stays in the inner block rather than leaving the outer one.
                        if (width > indents.Peek())
                        {
                            indents.Push(inner);
                            break;
                        }
                        Add(DedentToken);
                    }
                    if (width != indents.Peek())
                        Report(DiagnosticCatalog.InvalidIndentation, start, token.Text.Length, MessageId.MisalignedDedent);
                    lineIndentation = width;
                }
                physicalIndentation = width;
            }

            // A closer of another kind than the last bracket closes the one it matches: the brackets opened after that
            // one, in the innermost lambda's block or outside any, were never closed.
            if (
                IsCloser(token.Kind)
                && brackets is [.., var last]
                && Closer(last.Token.Kind) != token.Kind
                && opened[KindOf(token.Kind)].TryPeek(out var match)
                && match + 1 >= Outside()
            )
                CloseBrackets(match + 1, new TextSpan(start, token.Text.Length));

            if (EndsBlock(token.Kind))
                EndBlock();
            else if (IsCommaAfterBlock(i))
            {
                Report(DiagnosticCatalog.InvalidLambda, start, token.Text.Length, MessageId.CommaInLambdaBlock);
                EndBlock();
            }
            output.Add(token);
            lineOpen = true;
            previousEnd = start + token.Text.Length;
            // The `{` that ends a `namespace` line of C# opens no bracket: the lines it holds stay lines, which the parser
            // reads as the declarations of the file.
            if (token.Kind is OpenParenToken or OpenBracketToken or OpenBraceToken && !OpensNamespace(i))
                Push(new OpenBracket(token, start, line, physicalIndentation));
            else if (IsCloser(token.Kind) && brackets is [.., var open] && Closer(open.Token.Kind) == token.Kind)
                Pop();
            else if (token is { Kind: StringEndToken, Text: "" })
                brokenTextLine = line;
            if (brackets is [.., var innermost] && token.TrailingTrivia.Any(SwallowsCloser))
                brackets[^1] = innermost with { Commented = true };
        }
        return (output.ToImmutable(), diagnostics.ToImmutable());

        void Add(SyntaxKind kind) => output.Add(new GreenToken(kind, "", [], []));

        // A `{` that ends a line of exactly `namespace`, a dotted name and `{`, or stands alone on the line under
        // `namespace` and its name, with no bracket open: `namespace is {` and `namespace: Map<text, int> is {` open a map.
        bool OpensNamespace(int i) =>
            tokens[i].Kind == OpenBraceToken
            && brackets.Count == 0
            && (tokens[i + 1].Kind == EndOfFileToken || StartsLine(tokens[i], tokens[i + 1]))
            && NamespaceBefore(i) is { } keyword
            && (keyword == lineFirst || i == lineFirst);

        // The `namespace` that starts its line and is followed by a dotted name up to `end`, excluded, if any.
        int? NamespaceBefore(int end)
        {
            var at = end - 1;
            while (at >= 2 && tokens[at].Kind == IdentifierToken && tokens[at - 1].Kind == DotToken)
                at -= 2;
            return
                at >= 1
                && tokens[at].Kind == IdentifierToken
                && tokens[at - 1] is { Kind: IdentifierToken, Text: "namespace" }
                && (at == 1 || StartsLine(tokens[at - 2], tokens[at - 1]))
                ? at - 1
                : null;
        }

        void Push(OpenBracket open)
        {
            opened[KindOf(open.Token.Kind)].Push(brackets.Count);
            brackets.Add(open);
        }

        void Pop()
        {
            opened[KindOf(brackets[^1].Token.Kind)].Pop();
            brackets.RemoveAt(brackets.Count - 1);
        }

        void Report(
            DiagnosticDescriptor code,
            int start,
            int length,
            MessageId message,
            params ReadOnlySpan<MessageArgument> arguments
        ) => diagnostics.Add(new Diagnostic(code, message, [.. arguments], new TextSpan(start, length)));

        // A text left open swallowed the end of its line, closing brackets included: close the brackets of that line,
        // without a second error.
        void CloseBrokenText()
        {
            for (; brackets is [.., var last] && last.Line == brokenTextLine; Pop())
                Add(Closer(last.Token.Kind));
        }

        // The number of brackets open around the innermost lambda's block: lines join inside the others.
        int Outside() => blocks.TryPeek(out var block) ? block.Brackets : 0;

        // A bracket that closes the one around the innermost lambda's block.
        bool EndsBlock(SyntaxKind kind) => IsCloser(kind) && blocks.Count > 0 && brackets.Count == Outside();

        // A comma at the end of a lambda's block, before what leaves the block: no statement ends with a comma, so it
        // separates what the bracket holds. It belongs at the start of the next line.
        bool IsCommaAfterBlock(int i) =>
            tokens[i].Kind == CommaToken
            && blocks.TryPeek(out var block)
            && brackets.Count == block.Brackets
            && (
                tokens[i + 1].Kind == EndOfFileToken
                || StartsLine(tokens[i], tokens[i + 1])
                    && (IsCloser(tokens[i + 1].Kind) || Indentation(tokens[i + 1]).Length <= block.Base)
            );

        // Ends the innermost lambda's block; the line around it goes on. Only the end of the file ends a block with
        // brackets left open in it, since they join its lines: they close there, with no token to point at.
        void EndBlock()
        {
            CloseBrackets(Outside(), null);
            var block = blocks.Pop();
            Add(NewLineToken);
            for (; indents.Count > block.Levels; indents.Pop())
                Add(DedentToken);
            lineIndentation = block.LineIndentation;
        }

        // The brackets still open when a statement starts, at the end of a lambda's block or at the end of the file,
        // were never closed: one error, at the first one given, names every closer they need, with the token where
        // they close as second place. Empty tokens close them, so that the parser sees whole expressions.
        void CloseBrackets(int first, TextSpan? closedAt)
        {
            if (brackets.Count <= first)
                return;
            // The closers the line needs, innermost first; past a few, the help shows the first ones and `...`.
            const int shown = 8;
            var close =
                string.Concat(
                    brackets
                        .Skip(Math.Max(first, brackets.Count - shown))
                        .Reverse()
                        .Select(open => SyntaxFacts.GetText(Closer(open.Token.Kind)))
                ) + (brackets.Count - first > shown ? "..." : "");
            diagnostics.Add(
                new Diagnostic(
                    DiagnosticCatalog.UnclosedBracket,
                    brackets.Skip(first).Any(open => open.Commented)
                        ? MessageId.UnclosedBracketComment
                        : MessageId.UnclosedBracket,
                    [("open", brackets[first].Token.Text), ("close", close)],
                    new TextSpan(brackets[first].Position, 1),
                    closedAt
                )
            );
            for (; brackets.Count > first; Pop())
                Add(Closer(brackets[^1].Token.Kind));
        }
    }

    // The place of a kind of bracket in `opened`, for an opener or a closer.
    static int KindOf(SyntaxKind kind) =>
        kind switch
        {
            OpenParenToken or CloseParenToken => 0,
            OpenBracketToken or CloseBracketToken => 1,
            _ => 2,
        };

    static SyntaxKind Closer(SyntaxKind open) =>
        open switch
        {
            OpenParenToken => CloseParenToken,
            OpenBracketToken => CloseBracketToken,
            _ => CloseBraceToken,
        };

    static bool StartsLine(GreenToken previous, GreenToken token) =>
        previous.TrailingTrivia is [.., { Kind: EndOfLineTrivia }]
        || token.LeadingTrivia.Any(trivia => trivia.Kind == EndOfLineTrivia);

    // The spaces before a token that starts a line.
    static string Indentation(GreenToken token) =>
        token.LeadingTrivia is [.., { Kind: WhitespaceTrivia } whitespace] ? whitespace.Text : "";

    static bool IsCloser(SyntaxKind kind) => kind is CloseParenToken or CloseBracketToken or CloseBraceToken;

    // A `//` comment whose text holds a closer: the closer was meant as code.
    static bool SwallowsCloser(GreenTrivia trivia) =>
        trivia.Kind == CommentTrivia && trivia.Text.AsSpan().IndexOfAny(")]}") >= 0;

    // A comma on the line, outside brackets that open on it: the line is an element of the bracket around it.
    static bool HasComma(ImmutableArray<GreenToken> tokens, int i)
    {
        var depth = 0;
        for (var first = i; i == first || i < tokens.Length && !StartsLine(tokens[i - 1], tokens[i]); i++)
        {
            if (tokens[i].Kind == CommaToken && depth == 0)
                return true;
            if (tokens[i].Kind is OpenParenToken or OpenBracketToken or OpenBraceToken)
                depth++;
            else if (IsCloser(tokens[i].Kind) && --depth < 0)
                return false;
        }
        return false;
    }

    static bool IsContinuation(SyntaxKind kind) => kind is DotToken or PipeToken or ParallelPipeToken or FanOutToken;

    // Words that only start a statement or an item, never an expression, and `name is`, which starts a variable. Met
    // at the start of a line inside brackets, no deeper than the line that opened them, they show that a bracket was
    // never closed.
    static bool StartsStatement(ImmutableArray<GreenToken> tokens, int i) =>
        tokens[i].Kind == IdentifierToken && i + 1 < tokens.Length && tokens[i + 1].Kind == IsKeyword
        || tokens[i].Kind
            is MutKeyword
                or ConstKeyword
                or ReturnKeyword
                or ForKeyword
                or WhileKeyword
                or BreakKeyword
                or ContinueKeyword
                or PassKeyword
                or AssertKeyword
                or LockKeyword
                or ParallelKeyword
                or MatchKeyword
                or UseKeyword
                or ModuleKeyword
                or FnKeyword
                or PublicKeyword
                or InternalKeyword
                or PrivateKeyword
                or ProtectedKeyword
                or AbstractKeyword
                or SealedKeyword
                or VirtualKeyword
                or OverrideKeyword
                or PartialKeyword
                or StructKeyword
                or RecordKeyword
                or ClassKeyword
                or EnumKeyword
                or InterfaceKeyword
                or TypeKeyword
                or YieldKeyword;
}
