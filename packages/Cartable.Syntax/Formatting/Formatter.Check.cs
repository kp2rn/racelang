using Cartable.Syntax.Green;
using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax;

// The formatter checks its own text: a text that reads otherwise than its source is a bug, which no file must get.
public sealed partial class Formatter
{
    // The text that Format gives: checked against its source, unless it is the source itself.
    internal static string Checked(SyntaxTree source, string text) => CheckedTree(source, text).Text;

    // The tree of that text, which the findings are measured on.
    static SyntaxTree CheckedTree(SyntaxTree source, string text)
    {
        if (text == source.Text)
            return source;
        var formatted = SyntaxTree.Parse(text);
        return SameCode(source, formatted)
            ? formatted
            : throw new InvalidOperationException("the formatted text does not read as its source");
    }

    // The formatted text has no error, the same tokens and the same comments. What the formatter may change is left out:
    // spaces and line breaks, the comma after the last element of a list, the order of modifiers, and CRLF in a
    // multi-line text.
    internal static bool SameCode(SyntaxTree source, SyntaxTree formatted) =>
        formatted.Diagnostics.IsEmpty
        && Code(source.Root.Green).SequenceEqual(Code(formatted.Root.Green))
        && Comments(source.Root.Green).SequenceEqual(Comments(formatted.Root.Green));

    static List<(SyntaxKind Kind, string Text)> Code(GreenNode root)
    {
        var code = new List<(SyntaxKind Kind, string Text)>();
        foreach (var token in Tokens(root))
        {
            if (
                code is [.., (CommaToken, _)]
                && token.Kind is CloseParenToken or CloseBracketToken or CloseBraceToken or GreaterThanToken
            )
                code.RemoveAt(code.Count - 1);
            var text = token.Kind == StringTextToken ? token.Text.Replace("\r\n", "\n", StringComparison.Ordinal) : token.Text;
            code.Add((token.Kind, text));
            // Modifiers in one order: they stand next to each other only before a declaration.
            for (var i = code.Count - 1; i > 0 && Parser.IsModifier(code[i - 1].Kind) && Parser.IsModifier(code[i].Kind); i--)
                if (code[i].Kind < code[i - 1].Kind)
                    (code[i], code[i - 1]) = (code[i - 1], code[i]);
        }
        return code;
    }

    // The text of each comment, without its spaces, which the formatter aligns in doc comments.
    static IEnumerable<string> Comments(GreenNode root) =>
        Tokens(root)
            .SelectMany(token => token.LeadingTrivia.Concat(token.TrailingTrivia))
            .Where(trivia => trivia.Kind is CommentTrivia or DocCommentTrivia or ModuleDocCommentTrivia)
            .Select(trivia => string.Concat(trivia.Text.Where(character => !char.IsWhiteSpace(character))));
}
