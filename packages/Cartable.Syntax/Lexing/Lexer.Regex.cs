using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax;

// Regular expression literals (spec 2.4): `/pattern/flags`, read as written, on one line.
internal sealed partial class Lexer
{
    // A `/` where a value is expected starts a regular expression; after a value, it divides, as in JavaScript. A
    // built-in type ends a value too: `n as float / 2`, and so does a keyword that the parser reads as a name.
    bool AtValueStart() =>
        tokens.Count == 0
        || !SyntaxFacts.IsPredefinedType(tokens[^1].Kind)
            && !SyntaxFacts.IsFormerName(tokens[^1].Kind)
            && tokens[^1].Kind
                is not (
                    IdentifierToken
                    or IntLiteralToken
                    or FloatLiteralToken
                    or CharLiteralToken
                    or RegexLiteralToken
                    or StringEndToken
                    or CloseParenToken
                    or CloseBracketToken
                    or CloseBraceToken
                    or TrueKeyword
                    or FalseKeyword
                    or NoneKeyword
                    or SelfKeyword
                );

    SyntaxKind LexRegex()
    {
        var start = position;
        position++;
        // A `/` inside a character class, `[/]`, does not end the pattern; classes nest, as in `[a-z&&[^aeiou]]`.
        var classes = 0;
        while (position < text.Length && !IsLineBreak() && (Peek() != '/' || classes > 0))
        {
            if (Peek() == '\\' && position + 1 < text.Length && Peek(1) is not ('\n' or '\r'))
                position++;
            else if (Peek() == '[')
                classes++;
            else if (Peek() == ']' && classes > 0)
                classes--;
            position++;
        }
        if (Peek() != '/')
        {
            Report(DiagnosticCatalog.InvalidRegex, start, 1, MessageId.UnterminatedRegex);
            CheckTextDirection(start, MessageId.TextDirectionInText);
            return RegexLiteralToken;
        }
        position++;
        var flags = position;
        while (char.IsAsciiLetter(Peek()))
            position++;
        CheckTextDirection(start, MessageId.TextDirectionInText);
        // One error per literal: the first flag Race does not know, or the first one written twice.
        for (var i = flags; i < position; i++)
        {
            if ("imsx".Contains(text[i], StringComparison.Ordinal) && text.IndexOf(text[i], flags, i - flags) < 0)
                continue;
            Report(
                DiagnosticCatalog.InvalidRegex,
                i,
                1,
                text[i] == 'g' ? MessageId.RegexGlobalFlag : MessageId.InvalidRegexFlag,
                ("flag", text[i].ToString()),
                MessageArgument.Key("repeated", "imsx".Contains(text[i], StringComparison.Ordinal) ? "yes" : "no")
            );
            break;
        }
        return RegexLiteralToken;
    }
}
