using Cartable.Syntax.Green;
using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax;

// Separated lists and indented blocks, with the recovery shared by every rule that reads them.
internal sealed partial class Parser
{
    // Elements separated by commas, up to a closing bracket; a trailing comma is allowed.
    GreenNode? ParseSeparated(Func<GreenNode> parseElement, SyntaxKind close)
    {
        var elements = new List<GreenElement>();
        while (CurrentKind != close && CurrentKind is not (NewLineToken or EndOfFileToken))
        {
            var start = index;
            elements.Add(parseElement());
            if (CurrentKind == CommaToken)
                elements.Add(Eat());
            else if (StartsElement(CurrentKind) && index > start)
            {
                // After a lambda's block, the comma starts the next line.
                var comma = tokens[index - 1].Kind == DedentToken ? CurrentSpan.Start : PreviousEnd();
                Report(DiagnosticCatalog.MissingComma, new TextSpan(comma, 0), MessageId.MissingComma);
                elements.Add(Missing(CommaToken));
            }
            else
                break;
        }
        return List(elements);
    }

    // The elements of a tuple pattern or of a tuple type. `(a,)` is no tuple, as in ParseParenthesized.
    GreenNode? ParseTupleElements(Func<GreenNode> parseElement) =>
        InBrackets(() =>
        {
            var elements = ParseSeparated(parseElement, CloseParenToken);
            return
                elements is { SlotCount: 2 }
                && elements.GetSlot(0) is { FullWidth: > 0 } first
                && elements.GetSlot(1) is { } comma
                && Current is { Kind: CloseParenToken, Text.Length: > 0 }
                ? List([first, comma, parseElement()])
                : elements;
        });

    // A token that can start an expression, a type, a pattern or a parameter: what follows a forgotten comma.
    static bool StartsElement(SyntaxKind kind) =>
        SyntaxFacts.IsPredefinedType(kind)
        || kind
            is IdentifierToken
                or SelfKeyword
                or BaseKeyword
                or IntLiteralToken
                or FloatLiteralToken
                or CharLiteralToken
                or StringStartToken
                or TrueKeyword
                or FalseKeyword
                or NoneKeyword
                or OpenParenToken
                or OpenBracketToken
                or OpenBraceToken
                or MinusToken
                or TildeToken
                or NotKeyword
                or FnKeyword
                or LambdaKeyword
                or CopyofKeyword
                or CloneofKeyword
                or OriginalKeyword;

    // Elements separated by commas, up to the end of the line: `lock a, b`.
    GreenNode? ParseSeparatedOnLine(Func<GreenNode> parseElement)
    {
        var elements = new List<GreenElement> { parseElement() };
        while (CurrentKind == CommaToken)
        {
            elements.Add(Eat());
            elements.Add(parseElement());
        }
        return List(elements);
    }

    // `implements Sensor, Iterable<text>` and `T: Display + Clone`: named types with their separators.
    GreenNode ParseSeparatedNamedTypes(SyntaxKind separator)
    {
        var types = new List<GreenElement> { ParseNamedType() };
        while (CurrentKind == separator)
        {
            types.Add(Eat());
            types.Add(ParseNamedType());
        }
        // At least one type: the list is not empty, so not null.
        return List(types)!;
    }

    GreenNode ParseNamedType() =>
        GreenFactory.NamedType(
            ParsePath(),
            CurrentKind == LessThanToken
                ? GreenFactory.TypeArgumentList(
                    Eat(),
                    ParseSeparated(ParseTypeArgument, GreaterThanToken),
                    Expect(GreaterThanToken)
                )
                : null
        );

    // NEWLINE INDENT item {item} DEDENT, after a block header. A header without its block gets an empty one.
    (GreenToken NewLine, GreenToken Indent, GreenNode? Items, GreenToken Dedent) ParseIndented(Func<GreenNode> parseItem)
    {
        // An error on the header line, from this phase or an earlier one, already explains a missing block.
        var headerError = LineHasError();
        var errors = diagnostics.Count;
        if (CurrentKind == ColonToken && Peek(1) == NewLineToken)
        {
            // A Python habit: `for n in range(3):`.
            Report(DiagnosticCatalog.InvalidBlock, CurrentSpan, MessageId.HeaderColon);
            Skip();
        }
        else if (CurrentKind == OpenBraceToken)
        {
            Report(DiagnosticCatalog.InvalidBlock, CurrentSpan, MessageId.BracesBlock);
            while (CurrentKind is not (NewLineToken or EndOfFileToken))
                Skip();
        }
        // A Python habit, `if ready: start()`: the code after the `:` is reported once and skipped.
        else if (CurrentKind == ColonToken && Peek(1) is not (NewLineToken or EndOfFileToken))
        {
            var (span, from) = (CurrentSpan, index + 1);
            SkipToLineEnd();
            var code = Source(from, index);
            Report(
                DiagnosticCatalog.InvalidBlock,
                span,
                MessageId.InlineBlock,
                ("code", code.Length <= 40 && !code.Contains('\n') ? code : "...")
            );
        }
        else if (CurrentKind == EqualsToken)
            Report(DiagnosticCatalog.InvalidOperator, CurrentSpan, MessageId.EqualsInCondition);
        var newLine = ExpectNewLine(header: true);
        // Braces on the line under the header, as C# and Java write them: the layout joins them and the block into one
        // line, skipped with one error.
        if (CurrentKind == OpenBraceToken)
        {
            if (!headerError && diagnostics.Count == errors)
                Report(DiagnosticCatalog.InvalidBlock, CurrentSpan, MessageId.BracesBlock);
            SkipLine();
            return (newLine, Missing(IndentToken), null, Missing(DedentToken));
        }
        if (CurrentKind != IndentToken && (headerError || diagnostics.Count > errors))
            return (newLine, Missing(IndentToken), null, Missing(DedentToken));
        if (CurrentKind != IndentToken)
        {
            Report(DiagnosticCatalog.InvalidBlock, new TextSpan(PreviousEnd(), 0), MessageId.ExpectedBlock);
            return (newLine, Missing(IndentToken), null, Missing(DedentToken));
        }
        using var nesting = Nest();
        if (TooDeep)
        {
            ReportNesting(SpanOf(index + 1));
            SkipBlock();
            return (newLine, Missing(IndentToken), null, Missing(DedentToken));
        }
        var indent = Eat();
        var (items, dedent) = ParseItems(parseItem);
        return (newLine, indent, items, dedent);
    }

    // The items of an indented block, after its INDENT, and the DEDENT that ends it.
    (GreenNode? Items, GreenToken Dedent) ParseItems(Func<GreenNode> parseItem)
    {
        var items = new List<GreenElement>();
        var (strayIndents, afterError) = (0, false);
        while (CurrentKind != EndOfFileToken)
        {
            if (SkipStrayLayout(ref strayIndents, afterError))
                continue;
            if (CurrentKind == DedentToken)
                break;
            var (start, errors) = (index, diagnostics.Count);
            items.Add(parseItem());
            afterError = diagnostics.Count > errors;
            if (index == start)
                Skip();
        }
        return (List(items), Expect(DedentToken));
    }

    // Spec 3.3: an INDENT where no block starts is reported, unless the line above it has an error, which explains it.
    // It and its DEDENT are skipped, so the indented lines stay in the current list.
    bool SkipStrayLayout(ref int strayIndents, bool afterError)
    {
        if (CurrentKind == IndentToken)
        {
            if (!afterError)
                Report(DiagnosticCatalog.InvalidBlock, SpanOf(index + 1), MessageId.UnexpectedIndentation);
            Skip();
            strayIndents++;
            return true;
        }
        if (CurrentKind == DedentToken && strayIndents > 0)
        {
            Skip();
            strayIndents--;
            return true;
        }
        return false;
    }

    // The index of the bracket that closes the one at `open`, if it closes on the same line. The blocks of lambdas are
    // part of the line.
    int? ClosingBracket(int open)
    {
        var depth = 0;
        for (var i = open; i < tokens.Length; i++)
        {
            switch (tokens[i].Kind)
            {
                case OpenParenToken or OpenBracketToken or OpenBraceToken:
                    depth++;
                    break;
                case CloseParenToken or CloseBracketToken or CloseBraceToken when --depth == 0:
                    return i;
                case FatArrowToken when TokenAt(i + 1).Kind == NewLineToken && TokenAt(i + 2).Kind == IndentToken:
                    i = EndOfBlock(i + 2);
                    break;
                case NewLineToken or EndOfFileToken:
                    return null;
            }
        }
        return null;
    }

    // The index of the DEDENT that ends the block whose INDENT is at `indent`.
    int EndOfBlock(int indent)
    {
        var depth = 0;
        for (var i = indent; i < tokens.Length; i++)
            if (tokens[i].Kind == IndentToken)
                depth++;
            else if (tokens[i].Kind == DedentToken && --depth == 0)
                return i;
        return tokens.Length;
    }

    // Inside brackets, `else` is a fallback again (grammar note 2). A lambda's block is outside them, like any block.
    T InBrackets<T>(Func<T> parse, bool inside = true)
    {
        var outer = (elseEndsExpression, inBrackets, colonEndsPattern);
        (elseEndsExpression, inBrackets, colonEndsPattern) = (false, inside, false);
        var result = parse();
        (elseEndsExpression, inBrackets, colonEndsPattern) = outer;
        return result;
    }

    // A map key, a slice bound or a text hole: the `:` after it is not read as the type of a pattern.
    GreenNode ParseBeforeColon()
    {
        var outer = colonEndsPattern;
        colonEndsPattern = true;
        var result = ParseExpression();
        colonEndsPattern = outer;
        return result;
    }

    static GreenNode? List(List<GreenElement> elements) => GreenFactory.List([.. elements]);
}
