using System.Text.RegularExpressions;
using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax;

// Numbers (spec 2.4).
internal sealed partial class Lexer
{
    // Spec 2.4: "_" stands only between digits, a float has digits on both sides of ".", and there is no suffix.
    SyntaxKind LexNumber()
    {
        var start = position;
        if (Peek() == '0' && Peek(1) is 'x' or 'b' or 'o')
        {
            position += 2;
            SkipWord();
            if (!PrefixedNumber().IsMatch(text.AsSpan(start, position - start)))
                Report(
                    DiagnosticCatalog.InvalidNumber,
                    start,
                    position - start,
                    MessageId.InvalidNumber,
                    ("number", text[start..position]),
                    MessageArgument.Key(
                        "base",
                        text[start + 1] switch
                        {
                            'x' => "hexadecimal",
                            'b' => "binary",
                            _ => "octal",
                        }
                    ),
                    ("prefix", text[start..(start + 2)])
                );
            return IntLiteralToken;
        }

        var kind = IntLiteralToken;
        SkipDigits();
        // A range of Rust or Kotlin, `0..10`: Race calls `range`.
        if (Peek() == '.' && Peek(1) == '.')
        {
            var stop = position + 2;
            while (stop < text.Length && char.IsAsciiDigit(text[stop]))
                stop++;
            Report(
                DiagnosticCatalog.InvalidOperator,
                position,
                2,
                MessageId.RangeHabit,
                ("start", text[start..position]),
                ("stop", stop > position + 2 ? text[(position + 2)..stop] : "...")
            );
            return kind;
        }
        if (Peek() == '.' && char.IsAsciiDigit(Peek(1)))
        {
            position++;
            SkipDigits();
            kind = FloatLiteralToken;
        }
        else if (Peek() == '.' && !char.IsLetter(Peek(1)) && Peek(1) is not ('_' or '.'))
        {
            position++;
            Report(
                DiagnosticCatalog.InvalidNumber,
                start,
                position - start,
                MessageId.FloatWithoutFraction,
                ("number", text[start..position]),
                ("fixed", text[start..(position - 1)].TrimEnd('_') + ".0")
            );
            return FloatLiteralToken;
        }
        if (Peek() is 'e' or 'E' && (char.IsAsciiDigit(Peek(1)) || Peek(1) is '+' or '-' && char.IsAsciiDigit(Peek(2))))
        {
            position += char.IsAsciiDigit(Peek(1)) ? 1 : 2;
            SkipDigits();
            kind = FloatLiteralToken;
        }

        var end = position;
        SkipWord();
        var number = text[start..position];
        if (position > end)
        {
            // `10u8` is `10 as u8`; a suffix that is no type, such as the `L` of `10L`, is only dropped.
            var (digits, suffix) = (text[start..end], text[end..position]);
            var isType = SyntaxFacts.IsPredefinedType(SyntaxFacts.GetKeywordKind(suffix));
            Report(
                DiagnosticCatalog.InvalidNumber,
                start,
                number.Length,
                MessageId.NumberSuffix,
                ("number", number),
                ("fixed", isType ? $"{digits.TrimEnd('_')} as {suffix}" : digits.TrimEnd('_'))
            );
        }
        else if (!DecimalNumber().IsMatch(number))
            Report(
                DiagnosticCatalog.InvalidNumber,
                start,
                number.Length,
                MessageId.InvalidNumber,
                ("number", number),
                MessageArgument.Key("base", "decimal"),
                ("prefix", "")
            );
        return kind;
    }

    void SkipDigits()
    {
        while (char.IsAsciiDigit(Peek()) || Peek() == '_')
            position++;
    }

    void SkipWord()
    {
        while (char.IsLetterOrDigit(Peek()) || Peek() == '_')
            position++;
    }

    [GeneratedRegex(@"^[0-9]+(_[0-9]+)*(\.[0-9]+(_[0-9]+)*)?([eE][+-]?[0-9]+(_[0-9]+)*)?$")]
    private static partial Regex DecimalNumber();

    [GeneratedRegex("^(0x[0-9a-fA-F]+(_[0-9a-fA-F]+)*|0b[01]+(_[01]+)*|0o[0-7]+(_[0-7]+)*)$")]
    private static partial Regex PrefixedNumber();
}
