using System.Globalization;
using System.Text.RegularExpressions;
using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax;

// Characters and text literals, with their escapes, holes and formats (spec 2.4 and 2.5).
internal sealed partial class Lexer
{
    SyntaxKind LexChar()
    {
        var start = position++;
        var length = 0;
        while (position < text.Length && Peek() != '\'' && !IsLineBreak())
        {
            if (Peek() == '\\')
                LexEscape();
            else
                position += char.IsSurrogatePair(text, position) ? 2 : 1;
            length++;
        }
        CheckTextDirection(start, MessageId.TextDirectionInText);
        if (Peek() != '\'')
        {
            Report(DiagnosticCatalog.InvalidText, start, position - start, MessageId.UnterminatedChar);
            return CharLiteralToken;
        }
        position++;
        if (length != 1)
            Report(
                DiagnosticCatalog.InvalidText,
                start,
                position - start,
                length == 0 ? MessageId.EmptyChar : MessageId.LongChar,
                ("char", text[start..position]),
                ("count", length.ToString(CultureInfo.InvariantCulture)),
                // The same content as text: `'ab'` is `"ab"`, and a brace of the text is doubled, `'{}'` is `"{{}}"`.
                (
                    "text",
                    $"\"{text[(start + 1)..(position - 1)]
                        .Replace("\"", "\\\"", StringComparison.Ordinal)
                        .Replace("{", "{{", StringComparison.Ordinal)
                        .Replace("}", "}}", StringComparison.Ordinal)}\""
                )
            );
        return CharLiteralToken;
    }

    // Spec 2.4: \n \r \t \0 \\ \" \' and \u{XXXX}.
    void LexEscape()
    {
        var start = position++;
        if (Peek() is 'n' or 'r' or 't' or '0' or '\\' or '"' or '\'')
        {
            position++;
            return;
        }
        if (At("u{"))
        {
            position += 2;
            var digitsStart = position;
            while (char.IsAsciiHexDigit(Peek()))
                position++;
            var digits = text.AsSpan(digitsStart, position - digitsStart);
            var closed = Peek() == '}';
            if (closed)
                position++;
            if (
                closed
                && digits.Length is >= 1 and <= 6
                && int.Parse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture)
                    is <= 0x10FFFF
                        and not (>= 0xD800 and <= 0xDFFF)
            )
                return;
            Report(
                DiagnosticCatalog.InvalidText,
                start,
                position - start,
                MessageId.InvalidUnicodeEscape,
                ("escape", text[start..position])
            );
            return;
        }
        if (position < text.Length && !IsLineBreak())
            position += char.IsSurrogatePair(text, position) ? 2 : 1;
        Report(
            DiagnosticCatalog.InvalidText,
            start,
            position - start,
            MessageId.InvalidEscape,
            ("escape", text[start..position])
        );
    }

    // Words after an opening `"""` on its line. A `"""..."""` that stands alone on its line is the docstring of Python.
    // The check looks back over the spaces before the quotes and ahead within a short window, so that a line of many
    // quotes costs no more than another.
    void ReportTextOpening(int quotes)
    {
        const int window = 200;
        var before = quotes - 1;
        while (before >= 0 && text[before] is ' ' or '\t')
            before--;
        var from = quotes + 3;
        var span = Math.Min(window, text.Length - from);
        var close = before < 0 || text[before] == '\n' ? text.IndexOf("\"\"\"", from, span, StringComparison.Ordinal) : -1;
        if (close >= 0 && text.AsSpan(from, close - from).IndexOfAny('\n', '\r') < 0 && EndsLine(close + 3, from + span))
        {
            var words = text.AsSpan(from, close - from).Trim();
            Report(
                DiagnosticCatalog.InvalidText,
                quotes,
                3,
                MessageId.DocString,
                ("text", words.Length is > 0 and <= 40 && words.IndexOfAny('{', '}') < 0 ? words.ToString() : "..."),
                MessageArgument.Key("place", PlaceAbove(before + 1))
            );
        }
        else
            Report(DiagnosticCatalog.InvalidText, quotes, 3, MessageId.MultilineTextOpening);
    }

    // What a docstring documents, from the first word of the nearest line above it that holds code: the file when there
    // is none, a type after `class` or one of its kin, a function otherwise. The search stops after a few lines.
    string PlaceAbove(int lineStart)
    {
        var end = lineStart - 1;
        for (var lines = 0; end > 0 && lines < 8; lines++)
        {
            var start = text.LastIndexOf('\n', end - 1) + 1;
            var line = text.AsSpan(start, end - start).Trim();
            if (line.Length > 0 && line[0] != '#' && !line.StartsWith("//", StringComparison.Ordinal))
            {
                foreach (var word in line.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    if (word is not ("public" or "private" or "internal" or "protected" or "abstract" or "sealed"))
                        return word.TrimEnd(':') is "class" or "struct" or "record" or "interface" or "enum"
                            ? "type"
                            : "function";
                return "function";
            }
            end = start - 1;
        }
        return end <= 0 ? "module" : "function";
    }

    // Only spaces stand between a place and the end of its line, which comes before `limit` or ends the text.
    bool EndsLine(int at, int limit)
    {
        for (; at < limit && at < text.Length; at++)
            if (text[at] is '\n' or '\r')
                return true;
            else if (text[at] is not (' ' or '\t'))
                return false;
        return at == text.Length;
    }

    SyntaxKind LexOpeningQuote()
    {
        if (At("\"\"\""))
        {
            position += 3;
            if (!IsLineBreak())
                ReportTextOpening(position - 3);
            frames.Push(new Frame(Mode.MultiLineText, position));
        }
        else
            frames.Push(new Frame(Mode.Text, ++position));
        return StringStartToken;
    }

    // Inside a text literal: content, the "{" of a hole, or the closing quote.
    SyntaxKind LexContent()
    {
        var frame = frames.Peek();
        if (frame.Mode == Mode.FormatSpec)
            return LexFormatSpec(frame);

        var multiLine = frame.Mode == Mode.MultiLineText;
        if (multiLine ? At("\"\"\"") : Peek() == '"')
        {
            frames.Pop();
            if (multiLine)
                CheckMultiLineText(frame.Start);
            position += multiLine ? 3 : 1;
            return StringEndToken;
        }
        if (Peek() == '{' && Peek(1) != '{')
        {
            frames.Push(new Frame(Mode.Hole, position++) { SingleLine = !multiLine });
            return OpenBraceToken;
        }
        if (position == text.Length || !multiLine && IsLineBreak())
        {
            // The closing quote is missing: end the text here with an empty one.
            frames.Pop();
            if (multiLine)
                Report(DiagnosticCatalog.InvalidText, frame.Start - 3, 3, MessageId.UnterminatedMultilineText);
            else
                Report(DiagnosticCatalog.InvalidText, frame.Start - 1, 1, MessageId.UnterminatedText);
            return StringEndToken;
        }
        var contentStart = position;
        LexTextContent(multiLine);
        CheckTextDirection(contentStart, MessageId.TextDirectionInText);
        return StringTextToken;
    }

    // Text up to the closing quote, a hole or, in single-line text, the end of the line.
    void LexTextContent(bool multiLine)
    {
        while (position < text.Length)
        {
            if (multiLine ? At("\"\"\"") : (Peek() == '"' || IsLineBreak()))
                return;
            if (At("{{") || At("}}"))
                position += 2;
            else if (Peek() == '{')
                return;
            else if (Peek() == '}')
            {
                Report(DiagnosticCatalog.InvalidText, position, 1, MessageId.LoneBrace);
                position++;
            }
            else if (Peek() == '\\')
                LexEscape();
            else
                position++;
        }
    }

    // Spec 2.5: the closing """ stands alone on its line, and no content line is indented less than it.
    void CheckMultiLineText(int contentStart)
    {
        var closingLine = text.LastIndexOf('\n', position - 1) + 1;
        if (!text.AsSpan(closingLine, position - closingLine).IsWhiteSpace())
        {
            Report(DiagnosticCatalog.InvalidText, position, 3, MessageId.MultilineTextClosing);
            return;
        }
        var indentation = position - closingLine;
        for (var line = text.IndexOf('\n', contentStart) + 1; line > 0 && line < closingLine; )
        {
            var next = text.IndexOf('\n', line) + 1;
            var content = text.AsSpan(line, next - 1 - line).TrimEnd('\r');
            // The second place is the closing `"""`, whose indentation sets the margin.
            if (content.Length - content.TrimStart(' ').Length < indentation && !content.IsWhiteSpace())
                diagnostics.Add(
                    new Diagnostic(
                        DiagnosticCatalog.InvalidText,
                        MessageId.MultilineTextIndentation,
                        [],
                        new TextSpan(line, content.Length),
                        new TextSpan(position, 3)
                    )
                );
            line = next;
        }
    }

    SyntaxKind LexFormatSpec(Frame hole)
    {
        if (Peek() == '}')
        {
            frames.Pop();
            position++;
            return CloseBraceToken;
        }
        if (position == text.Length || Peek() == '"' || IsLineBreak())
            return CloseUnclosedHole(hole);

        var start = position;
        while (position < text.Length && Peek() is not ('}' or '"') && !IsLineBreak())
            position++;
        var spec = text[start..position];
        if (!FormatSpec().IsMatch(spec))
        {
            var python = spec.Length > 1 && spec[^1] is 'f' or 'd' or 's' && FormatSpec().IsMatch(spec[..^1]);
            Report(
                DiagnosticCatalog.InvalidText,
                start,
                spec.Length,
                python ? MessageId.PythonFormatSpec : MessageId.InvalidFormatSpec,
                ("spec", spec),
                ("fixed", python ? spec[..^1] : spec),
                ("letter", spec[^1..])
            );
        }
        return FormatSpecToken;
    }

    // The text or the file ends before the hole's "}": report it at the "{" and close the hole with an empty "}".
    SyntaxKind CloseUnclosedHole(Frame hole)
    {
        frames.Pop();
        Report(DiagnosticCatalog.InvalidText, hole.Start, 1, MessageId.UnclosedHole);
        return CloseBraceToken;
    }

    // Spec 2.5: [[fill]align][sign][#][0][width][.precision][type].
    [GeneratedRegex(@"^(.?[<^>])?[+-]?#?0?[0-9]*(\.[0-9]+)?[xXobeE]?$")]
    private static partial Regex FormatSpec();
}
