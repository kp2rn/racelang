using Cartable.Syntax.Green;
using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax;

// Patterns: grammar.ebnf, "patterns", and spec 9.
internal sealed partial class Parser
{
    GreenNode ParsePattern()
    {
        var first = ParseSinglePattern();
        if (CurrentKind != BarToken)
            return first;
        var alternatives = new List<GreenElement> { first };
        while (CurrentKind == BarToken)
        {
            alternatives.Add(Eat());
            alternatives.Add(ParseSinglePattern());
        }
        return GreenFactory.OrPattern(List(alternatives));
    }

    // Spec 9. `some`, `ok`, `err` and `range` are keywords only at the start of a pattern. Where a pattern is tested
    // (a `match` arm, an `is`), a name may carry a type, `d: Dog`, and `ok` and `err` stand alone; where
    // a pattern declares names (a variable, `for`), they are plain names.
    GreenNode ParseSinglePattern()
    {
        using var nesting = Nest();
        if (TooDeep)
            return SkipNested(GreenFactory.NamePattern(Missing(IdentifierToken)), pattern: true);
        switch (CurrentKind)
        {
            case IdentifierToken
                when Current.Text is "some" or "ok" or "err" && (StartsPattern(Peek(1)) || AtKeywordPattern(1)):
                var (span, keyword) = (CurrentSpan, Eat());
                var inner = ParseSinglePattern();
                // `_` is the name token of the pattern, however it is typed: a comment after it is no part of it.
                if (
                    !declaringNames
                    && keyword.Text == "err"
                    && inner is { Kind: NamePattern or TypedPattern }
                    && inner.GetSlot(0) is GreenToken { Text: "_" }
                )
                    Report(DiagnosticCatalog.InvalidPattern, span, MessageId.ErrorNeedsName);
                return GreenFactory.WrappedPattern(keyword, inner);
            case IdentifierToken when Current.Text == "err" && AtTypedPattern():
                // `err: OutOfStock` has no name: one error, and the type is read so that nothing is left behind.
                Report(DiagnosticCatalog.InvalidPattern, CurrentSpan, MessageId.ErrorNeedsName);
                return GreenFactory.TypedPattern(Eat(), Eat(), ParseValueType());
            case IdentifierToken when !declaringNames && Current.Text is "ok" or "err":
                if (Current.Text == "err")
                    Report(DiagnosticCatalog.InvalidPattern, CurrentSpan, MessageId.ErrorNeedsName);
                return GreenFactory.WrappedPattern(Eat(), null);
            case IdentifierToken when AtTypedPattern():
                return GreenFactory.TypedPattern(Eat(), Eat(), ParseValueType());
            case IdentifierToken when Current.Text == "range" && Peek(1) == OpenParenToken:
                return GreenFactory.RangePattern(
                    Eat(),
                    Eat(),
                    ParseLiteralPattern(),
                    Expect(CommaToken),
                    ParseLiteralPattern(),
                    Expect(CloseParenToken)
                );
            case IdentifierToken when Peek(1) == OpenParenToken:
                return GreenFactory.VariantPattern(
                    Eat(),
                    Eat(),
                    InBrackets(() => ParseSeparated(ParseFieldPattern, CloseParenToken)),
                    Expect(CloseParenToken)
                );
            case IdentifierToken:
                return GreenFactory.NamePattern(Eat());
            case OpenParenToken:
                return GreenFactory.TuplePattern(Eat(), ParseTupleElements(ParsePattern), Expect(CloseParenToken));
            case MinusToken
            or IntLiteralToken
            or FloatLiteralToken
            or CharLiteralToken
            or StringStartToken
            or TrueKeyword
            or FalseKeyword
            or NoneKeyword:
                return ParseLiteralPattern();
            default:
                if (AtKeywordPattern())
                    return AtTypedPattern()
                        ? GreenFactory.TypedPattern(ExpectName(), Eat(), ParseValueType())
                        : GreenFactory.NamePattern(ExpectName());
                Report(DiagnosticCatalog.InvalidPattern, CurrentSpan, MessageId.ExpectedPattern, Describe("found", Current));
                return GreenFactory.NamePattern(Missing(IdentifierToken));
        }
    }

    // `name: Type`, where a pattern is tested. A `:` that ends its line is the Python habit of a block header, and in a
    // map key, a slice bound or a text hole the `:` belongs to the brackets: parentheses read a typed pattern again.
    // The token after the `:` must start a type: `if a is d: pass` is a one-line header of another language, not a type.
    bool AtTypedPattern() => !declaringNames && !colonEndsPattern && Peek(1) == ColonToken && StartsType(Peek(2));

    // A keyword in the place of a name; where a pattern is tested, only a word that inheritance or copies made a
    // keyword and that ends the pattern or takes a type: `x is self.y` is another mistake.
    bool AtKeywordPattern(int offset = 0) =>
        AtKeywordName(offset)
        && (
            declaringNames
            || SyntaxFacts.IsFormerName(Peek(offset))
                && (
                    Peek(offset + 1)
                    is FatArrowToken
                        or IfKeyword
                        or ElseKeyword
                        or AndKeyword
                        or OrKeyword
                        or XorKeyword
                        or BarToken
                        or CommaToken
                        or CloseParenToken
                        or CloseBracketToken
                        or CloseBraceToken
                        or ColonToken
                        or NewLineToken
                )
        );

    // `0`, or `status: Paid` (a field by name), in `Type(...)`; `item: d: Dog` names the field, then types the element.
    GreenNode ParseFieldPattern() =>
        AtName() && Peek(1) == ColonToken && Peek(2) != NewLineToken
            ? GreenFactory.FieldPattern(ExpectName(), Eat(), ParsePattern())
            : GreenFactory.FieldPattern(null, null, ParsePattern());

    GreenNode ParseLiteralPattern()
    {
        var value = CurrentKind switch
        {
            MinusToken => GreenFactory.UnaryExpression(
                Eat(),
                GreenFactory.LiteralExpression(CurrentKind is FloatLiteralToken ? Eat() : Expect(IntLiteralToken))
            ),
            StringStartToken => ParseText(),
            IntLiteralToken or FloatLiteralToken or CharLiteralToken or TrueKeyword or FalseKeyword or NoneKeyword =>
                GreenFactory.LiteralExpression(Eat()),
            _ => GreenFactory.LiteralExpression(Expect(IntLiteralToken)),
        };
        return GreenFactory.LiteralPattern(value);
    }

    static bool StartsPattern(SyntaxKind kind) =>
        kind
            is IdentifierToken
                or OpenParenToken
                or MinusToken
                or IntLiteralToken
                or FloatLiteralToken
                or CharLiteralToken
                or StringStartToken
                or TrueKeyword
                or FalseKeyword
                or NoneKeyword;
}
