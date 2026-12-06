using System.Globalization;
using System.Text.RegularExpressions;
using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax;

// Operators and punctuation (spec 2.6), and the characters that start no token.
internal sealed partial class Lexer
{
    // The text between backticks as Race writes it, between double quotes and with `{x}` for `${x}`: when it ends on
    // its line within a short window and its holes hold names only, so that the help is Race that means the same.
    string? Backticked(int open)
    {
        var close = text.IndexOf('`', open + 1, Math.Min(80, text.Length - open - 1));
        if (close < 0)
            return null;
        var content = text.AsSpan(open + 1, close - open - 1);
        return content.IndexOfAny('\n', '\r') < 0 && SimpleTemplate().IsMatch(content)
            ? "\"" + content.ToString().Replace("${", "{", StringComparison.Ordinal) + "\""
            : null;
    }

    // Letters, spaces and signs of a template, and holes that hold a name, `${count}`, `${todo.title}`, `${xs[0]}`.
    [GeneratedRegex(@"^(?:[^`{}$""\\]|\$\{[A-Za-z_][A-Za-z0-9_.]*(?:\[[A-Za-z0-9_.]+\])*\})*$")]
    private static partial Regex SimpleTemplate();

    SyntaxKind LexPunctuation()
    {
        var (kind, length) = (Peek(), Peek(1), Peek(2)) switch
        {
            ('|', '|', '>') => (ParallelPipeToken, 3),
            // `===` and `!==` of JavaScript, reported below and read as `==` and `!=`.
            ('=', '=', '=') => (EqualsEqualsToken, 3),
            ('!', '=', '=') => (BangEqualsToken, 3),
            ('|', '*', '>') => (FanOutToken, 3),
            ('<', '<', '=') => (LessThanLessThanEqualsToken, 3),
            ('*', '*', _) => (StarStarToken, 2),
            ('=', '=', _) => (EqualsEqualsToken, 2),
            ('!', '=', _) => (BangEqualsToken, 2),
            ('<', '=', _) => (LessThanEqualsToken, 2),
            ('>', '=', _) => (GreaterThanEqualsToken, 2),
            ('<', '<', _) => (LessThanLessThanToken, 2),
            ('+', '=', _) => (PlusEqualsToken, 2),
            ('-', '=', _) => (MinusEqualsToken, 2),
            ('*', '=', _) => (StarEqualsToken, 2),
            ('/', '=', _) => (SlashEqualsToken, 2),
            ('%', '=', _) => (PercentEqualsToken, 2),
            ('&', '=', _) => (AmpersandEqualsToken, 2),
            ('|', '=', _) => (BarEqualsToken, 2),
            ('^', '=', _) => (CaretEqualsToken, 2),
            ('|', '>', _) => (PipeToken, 2),
            ('-', '>', _) => (ArrowToken, 2),
            ('=', '>', _) => (FatArrowToken, 2),
            ('+', _, _) => (PlusToken, 1),
            ('-', _, _) => (MinusToken, 1),
            ('*', _, _) => (StarToken, 1),
            ('/', _, _) => (SlashToken, 1),
            ('%', _, _) => (PercentToken, 1),
            ('<', _, _) => (LessThanToken, 1),
            ('>', _, _) => (GreaterThanToken, 1),
            ('=', _, _) => (EqualsToken, 1),
            ('!', _, _) => (BangToken, 1),
            ('&', _, _) => (AmpersandToken, 1),
            ('|', _, _) => (BarToken, 1),
            ('^', _, _) => (CaretToken, 1),
            ('~', _, _) => (TildeToken, 1),
            ('?', _, _) => (QuestionToken, 1),
            ('.', _, _) => (DotToken, 1),
            (',', _, _) => (CommaToken, 1),
            (':', _, _) => (ColonToken, 1),
            ('@', _, _) => (AtToken, 1),
            _ => (BadToken, char.IsSurrogatePair(text, position) ? 2 : 1),
        };
        if (length == 3 && kind is EqualsEqualsToken or BangEqualsToken)
            Report(
                DiagnosticCatalog.InvalidOperator,
                position,
                3,
                MessageId.UseWordOperator,
                ("word", kind == EqualsEqualsToken ? "==" : "!="),
                ("symbol", text.Substring(position, 3))
            );
        // `??` of C# and JavaScript.
        else if (kind == QuestionToken && Peek(1) == '?')
            Report(
                DiagnosticCatalog.InvalidOperator,
                position,
                2,
                MessageId.UseWordOperator,
                ("word", "else"),
                ("symbol", "??")
            );
        // `$"..."` of C#, and the backticks of JavaScript: every text of Race is interpolated.
        else if (kind == BadToken && text[position] == '$' && Peek(1) == '"')
            Report(DiagnosticCatalog.InvalidText, position, 1, MessageId.TextPrefix, ("prefix", "$"));
        else if (kind == BadToken && text[position] == '`')
        {
            var written = Backticked(position);
            Report(
                DiagnosticCatalog.InvalidText,
                position,
                1,
                MessageId.BacktickText,
                MessageArgument.Key("shown", written is null ? "no" : "yes"),
                ("text", written ?? "")
            );
        }
        // A carriage return alone is already reported, as everywhere else (CheckCarriageReturns).
        else if (kind == BadToken && text[position] != '\r')
        {
            var character = text.Substring(position, length);
            // An invisible character is named rather than printed; printed, a format character such as U+202E would
            // reorder the message itself.
            var shown =
                char.IsControl(character[0])
                || char.IsWhiteSpace(character[0])
                || char.GetUnicodeCategory(character[0]) == UnicodeCategory.Format
                    ? $"U+{(int)character[0]:X4}"
                    : $"`{character}`";
            Report(
                DiagnosticCatalog.UnexpectedCharacter,
                position,
                length,
                character switch
                {
                    ";" => MessageId.NoSemicolon,
                    "\\" => MessageId.NoLineContinuation,
                    "#" => Peek(1) == '[' ? MessageId.Attribute : MessageId.HashComment,
                    _ => MessageId.UnexpectedCharacter,
                },
                ("character", shown)
            );
        }
        position += length;
        return kind;
    }
}
