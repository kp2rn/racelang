using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Cartable.Syntax;

/// <summary>
/// Lays out a diagnostic as the command line shows it: its slug and message, its place and code, then its source line
/// marked below. The layout is made of styled pieces, so that the command line colors it and tests
/// read it as plain text, from the same code. The label and the message are in the language asked for; the slug, the
/// code, the path and the source are the same in all.
/// </summary>
public static class DiagnosticFormatter
{
    /// <summary>What separates the code from the place before it, on the line of the place.</summary>
    public const string CodeSeparator = "  ";

    // The most UTF-16 code units of a source line shown under a diagnostic, as rustc's 140 columns.
    const int Window = 140;

    // Where the lines of each text start, found once per text and kept while the text lives: counting the line breaks
    // before each diagnostic made laying out the errors of a file cost the size of the file for each one.
    static readonly ConditionalWeakTable<string, int[]> LineStarts = [];

    static int[] LineStartsOf(string text)
    {
        List<int> starts = [0];
        for (var at = text.IndexOf('\n'); at >= 0; at = text.IndexOf('\n', at + 1))
            starts.Add(at + 1);
        return [.. starts];
    }

    /// <summary>
    /// <code>
    /// error[invalid-declaration]: Race declares a name with `is`, not `=`: write `mut total is ...`. ...
    ///  --> main.race:3:15  3015
    ///   |
    /// 3 |     mut total = 0
    ///   |               ^
    /// </code>
    /// </summary>
    public static ImmutableArray<DiagnosticLine> Layout(
        Diagnostic diagnostic,
        string text,
        string path,
        CultureInfo? culture = null
    )
    {
        culture ??= CultureInfo.CurrentUICulture;
        var start = Math.Min(diagnostic.Span.Start, text.Length);
        var starts = LineStarts.GetValue(text, LineStartsOf);
        // The line of the place: the last one that starts at or before it.
        var found = Array.BinarySearch(starts, start);
        var lineIndex = found >= 0 ? found : ~found - 1;
        var lineStart = starts[lineIndex];
        var lineEnd = lineIndex + 1 < starts.Length ? starts[lineIndex + 1] - 1 : text.Length;
        if (lineEnd < text.Length && lineEnd > lineStart && text[lineEnd - 1] == '\r')
            lineEnd--;
        // A line longer than the window shows the part around the place, cut with `...`: a line of 100 KB is not printed
        // for each of its errors. A pair of UTF-16 code units is not cut.
        var from = lineEnd - lineStart <= Window ? lineStart : Math.Clamp(start - Window / 2, lineStart, lineEnd - Window);
        var to = Math.Min(lineEnd, from + Window);
        if (from > lineStart && char.IsLowSurrogate(text[from]))
            from--;
        if (to < lineEnd && char.IsLowSurrogate(text[to]))
            to++;
        var line = (from > lineStart ? "..." : "") + SyntaxFacts.Visible(text[from..to]) + (to < lineEnd ? "..." : "");
        // The column of `path:line:column` counts UTF-16 code units, as TextSpan and the Language Server Protocol do;
        // the marks are placed by the columns the characters take on screen.
        var column = start - lineStart;
        var at = start - from + (from > lineStart ? 3 : 0);
        var shown = line.AsSpan(0, Math.Min(at, line.Length));
        var marked = at < line.Length ? line.AsSpan(at, Math.Min(diagnostic.Span.Length, line.Length - at)) : [];
        var indent = DisplayWidth.Of(shown) + Math.Max(0, at - line.Length);
        var marks = Math.Max(1, DisplayWidth.Of(marked));
        var number = (lineIndex + 1).ToString(CultureInfo.InvariantCulture);
        var gutter = new string(' ', number.Length);
        var label = Languages.Format(Messages.Template(MessageId.ErrorLabel, culture), culture, ("slug", diagnostic.Slug));
        var header = Languages.FormatParts(
            Messages.Template(MessageId.DiagnosticHeader, culture),
            culture,
            ("label", label),
            ("message", diagnostic.GetMessage(culture))
        );
        return
        [
            new([
                .. header.Select(part => new DiagnosticPiece(
                    part.Text,
                    part.Hole == "label" ? DiagnosticStyle.Error : DiagnosticStyle.Message
                )),
            ]),
            new([
                new($"{gutter}--> ", DiagnosticStyle.Gutter),
                new($"{path}:{number}:{column + 1}", DiagnosticStyle.Plain),
                new(CodeSeparator + diagnostic.Code, DiagnosticStyle.Code),
            ]),
            new([new($"{gutter} |", DiagnosticStyle.Gutter)]),
            new([new($"{number} | ", DiagnosticStyle.Gutter), new(line, DiagnosticStyle.Plain)]),
            new([
                new($"{gutter} | ", DiagnosticStyle.Gutter),
                new(new string(' ', indent) + new string('^', marks), DiagnosticStyle.Marks),
            ]),
        ];
    }

    /// <summary>The layout of <see cref="Layout"/> as plain text, one line break after each line.</summary>
    /// <param name="diagnostic">A diagnostic of <paramref name="text"/>.</param>
    /// <param name="text">The source the diagnostic was found in.</param>
    /// <param name="path">The path to show, as the user typed it.</param>
    /// <param name="culture">The language of the message; the current UI language when null.</param>
    /// <returns>The lines of the diagnostic, as <c>tests/errors</c> freezes them.</returns>
    /// <example>
    /// <code>
    /// var source = "private fn main()\n    total: int = 0\n";
    /// var diagnostic = SyntaxTree.Parse(source).Diagnostics[0];
    /// Console.Write(DiagnosticFormatter.Format(diagnostic, source, "main.race", CultureInfo.GetCultureInfo("en")));
    /// // error[invalid-declaration]: Race declares a name with `is`, not `=`: write `total: int is ...`. ...
    /// //  --> main.race:2:16  3015
    /// </code>
    /// </example>
    public static string Format(Diagnostic diagnostic, string text, string path, CultureInfo? culture = null) =>
        string.Concat(Layout(diagnostic, text, path, culture).Select(line => line + "\n"));
}
