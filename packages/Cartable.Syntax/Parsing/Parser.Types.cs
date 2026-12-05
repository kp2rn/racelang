using Cartable.Syntax.Green;
using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax;

// Types: grammar.ebnf, "types".
internal sealed partial class Parser
{
    GreenNode ParseType()
    {
        using var nesting = Nest();
        if (TooDeep)
            return SkipNested(MissingType(), type: true);
        var type = ParseValueType();
        return CurrentKind == BangToken ? GreenFactory.ResultType(type, Eat(), ParseValueType()) : type;
    }

    GreenNode ParseValueType()
    {
        var type = ParsePrimaryType();
        while (CurrentKind == OpenBracketToken)
        {
            var open = Eat();
            var size = CurrentKind switch
            {
                IntLiteralToken => GreenFactory.LiteralType(Eat()),
                var kind when kind == IdentifierToken || SyntaxFacts.IsFormerName(kind) => GreenFactory.NamedType(
                    ParsePath(),
                    null
                ),
                _ => null,
            };
            type = GreenFactory.ArrayType(type, open, size, Expect(CloseBracketToken));
        }
        return CurrentKind == QuestionToken ? GreenFactory.OptionalType(type, Eat()) : type;
    }

    GreenNode ParsePrimaryType()
    {
        if (SyntaxFacts.IsPredefinedType(CurrentKind))
            return GreenFactory.PredefinedType(Eat());
        switch (CurrentKind)
        {
            case var kind when kind == IdentifierToken || SyntaxFacts.IsFormerName(kind):
                return ParseNamedType();
            case OpenParenToken:
                return GreenFactory.TupleType(Eat(), ParseTupleElements(ParseType), Expect(CloseParenToken));
            case FnKeyword:
                return GreenFactory.FunctionType(
                    Eat(),
                    Expect(OpenParenToken),
                    InBrackets(() => ParseSeparated(ParseType, CloseParenToken)),
                    Expect(CloseParenToken),
                    ParseReturnClause(ParseType)
                );
            default:
                Report(DiagnosticCatalog.UnexpectedToken, CurrentSpan, MessageId.ExpectedType, Describe("found", Current));
                return MissingType();
        }
    }

    static GreenNode MissingType() =>
        GreenFactory.NamedType(GreenFactory.Path(GreenFactory.List(Missing(IdentifierToken))), null);

    GreenNode ParseTypeArgument() => CurrentKind == IntLiteralToken ? GreenFactory.LiteralType(Eat()) : ParseType();
}
