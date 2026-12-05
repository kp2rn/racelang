using System.Globalization;
using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax;

// Operators and punctuation (spec 2.6), and the characters that start no token.
internal sealed partial class Lexer
{
    SyntaxKind LexPunctuation()
    {
        var (kind, length) = (Peek(), Peek(1), Peek(2)) switch
        {
            ('|', '|', '>') => (ParallelPipeToken, 3),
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
        // A carriage return alone is already reported, as everywhere else (CheckCarriageReturns).
        if (kind == BadToken && text[position] != '\r')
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
