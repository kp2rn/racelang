using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Cartable.Syntax;

/// <summary>
/// Lays out a diagnostic as the command line shows it: its label and message, its place and code, its source line marked
/// below, a second place if it has one, then what to write and why. The layout is made of styled pieces, so that the
/// command line colors it and tests read it as plain text, from the same code. The words are in the language asked for;
/// the slug, the code, the path and the source are the same in all.
/// </summary>
public static class DiagnosticFormatter
{
    /// <summary>What separates the code from the place before it, on the line of the place.</summary>
    public const string CodeSeparator = "  ";

    // The most UTF-16 code units of a source line shown under a diagnostic, as rustc's 140 columns.
    const int Window = 140;

    // The most lines that the note of a repeated message lists: a file with the same mistake on every line names the
    // first ones and counts the others.
    const int ListedLines = 10;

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

    // The index of the line of a place: the last one that starts at or before it.
    static int LineOf(int position, int[] starts) =>
        Array.BinarySearch(starts, position) is var found && found >= 0 ? found : ~found - 1;

    // The index of the line of a place in a text, from the lines found once per text.
    internal static int LineOf(int position, string text) =>
        LineOf(Math.Min(position, text.Length), LineStarts.GetValue(text, LineStartsOf));

    // A place as an excerpt shows it: its line, cut around the place when it is long, the column of the place, and the
    // marks under it.
    readonly record struct Excerpt(int Line, string Text, int Column, int Indent, int Marks)
    {
        public string Number => (Line + 1).ToString(CultureInfo.InvariantCulture);
    }

    static Excerpt ExcerptOf(TextSpan span, string text, int[] starts)
    {
        var start = Math.Min(span.Start, text.Length);
        var lineIndex = LineOf(start, starts);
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
        var at = start - from + (from > lineStart ? 3 : 0);
        var shown = line.AsSpan(0, Math.Min(at, line.Length));
        var marked = at < line.Length ? line.AsSpan(at, Math.Min(span.Length, line.Length - at)) : [];
        return new(
            lineIndex,
            line,
            start - lineStart,
            DisplayWidth.Of(shown) + Math.Max(0, at - line.Length),
            Math.Max(1, DisplayWidth.Of(marked))
        );
    }

    /// <summary>
    /// <code>
    /// error[invalid-declaration]: Race declares a name with `is`, not `=`
    ///  --> main.race:3:15  3014
    ///   |
    /// 3 |     mut total = 0
    ///   |               ^
    ///   = help: write `mut total is 0`
    ///   = note: `=` changes the value of a name declared with `mut`
    /// </code>
    /// </summary>
    public static ImmutableArray<DiagnosticLine> Layout(
        Diagnostic diagnostic,
        string text,
        string path,
        CultureInfo? culture = null
    ) => Layout(diagnostic, text, path, culture ?? CultureInfo.CurrentUICulture, []);

    /// <summary>
    /// The diagnostics of a text, in their order, as the command line shows them: a message that comes back in the text
    /// with the same values is shown once, and its last note lists the other lines where it does. A diagnostic with a
    /// second place is always shown, since its second place differs.
    /// </summary>
    /// <param name="diagnostics">The diagnostics of <paramref name="text"/>, in the order of their places.</param>
    /// <param name="text">The source the diagnostics were found in.</param>
    /// <param name="path">The path to show, as the user typed it.</param>
    /// <param name="culture">The language of the messages; the current UI language when null.</param>
    /// <returns>The layout of each message shown.</returns>
    public static ImmutableArray<ImmutableArray<DiagnosticLine>> Layout(
        IEnumerable<Diagnostic> diagnostics,
        string text,
        string path,
        CultureInfo? culture = null
    ) => Layout(diagnostics, text, path, culture, int.MaxValue).Shown;

    /// <summary>
    /// The first messages of a text laid out as <see cref="Layout(IEnumerable{Diagnostic}, string, string, CultureInfo?)"/>
    /// lays out all, and how many diagnostics the others hold: a file with thousands of errors costs the grouping of each,
    /// and the layout of the messages shown only.
    /// </summary>
    /// <param name="diagnostics">The diagnostics of <paramref name="text"/>, in the order of their places.</param>
    /// <param name="text">The source the diagnostics were found in.</param>
    /// <param name="path">The path to show, as the user typed it.</param>
    /// <param name="culture">The language of the messages; the current UI language when null.</param>
    /// <param name="limit">The most messages to lay out.</param>
    /// <returns>
    /// The layout of the first messages, and the diagnostics of the messages not shown, each place of a repeat counted.
    /// </returns>
    public static (ImmutableArray<ImmutableArray<DiagnosticLine>> Shown, int Hidden) Layout(
        IEnumerable<Diagnostic> diagnostics,
        string text,
        string path,
        CultureInfo? culture,
        int limit
    )
    {
        var language = culture ?? CultureInfo.CurrentUICulture;
        var starts = LineStarts.GetValue(text, LineStartsOf);
        // A phrase stands for its text in the key: the same phrase gives the same text in a language.
        var groups = new Dictionary<(DiagnosticDescriptor, MessageId, string, int), List<Diagnostic>>();
        var order = new List<List<Diagnostic>>();
        foreach (var diagnostic in diagnostics)
        {
            var key = (
                diagnostic.Descriptor,
                diagnostic.Message,
                string.Join(
                    '\n',
                    diagnostic.Arguments.Select(argument => argument.Phrase is { } phrase ? $"#{phrase}" : argument.Text)
                ),
                diagnostic.Related is null ? -1 : diagnostic.Span.Start
            );
            if (!groups.TryGetValue(key, out var group))
            {
                groups[key] = group = [];
                order.Add(group);
            }
            group.Add(diagnostic);
        }
        return (
            [
                .. order
                    .Take(limit)
                    .Select(group =>
                        Layout(
                            group[0],
                            text,
                            path,
                            language,
                            [
                                .. group
                                    .Select(other => LineOf(Math.Min(other.Span.Start, text.Length), starts) + 1)
                                    .Distinct()
                                    .Skip(1),
                            ]
                        )
                    ),
            ],
            order.Skip(limit).Sum(group => group.Count)
        );
    }

    static ImmutableArray<DiagnosticLine> Layout(
        Diagnostic diagnostic,
        string text,
        string path,
        CultureInfo culture,
        int[] sameOnLines
    )
    {
        var starts = LineStarts.GetValue(text, LineStartsOf);
        var main = ExcerptOf(diagnostic.Span, text, starts);
        var second = diagnostic.Related is { } related ? ExcerptOf(related, text, starts) : (Excerpt?)null;
        var width = Math.Max(main.Number.Length, second?.Number.Length ?? 0);
        var gutter = new string(' ', width);
        var error = diagnostic.Descriptor.Severity == DiagnosticSeverity.Error;
        var style = error ? DiagnosticStyle.Error : DiagnosticStyle.Warning;
        var label = Languages.Format(
            Messages.Template(MessageId.DiagnosticLabel, culture),
            culture,
            ("severity", new MessageKey(error ? "error" : "warning")),
            ("slug", diagnostic.Slug)
        );
        var header = Languages.FormatParts(
            Messages.Template(MessageId.DiagnosticHeader, culture),
            culture,
            ("label", label),
            ("message", diagnostic.GetMessage(culture))
        );
        var lines = new List<DiagnosticLine>
        {
            new([
                .. header.Select(part => new DiagnosticPiece(
                    part.Text,
                    part.Hole == "label" ? style : DiagnosticStyle.Message
                )),
            ]),
            new([
                new($"{gutter}--> ", DiagnosticStyle.Gutter),
                new($"{path}:{main.Number}:{main.Column + 1}", DiagnosticStyle.Plain),
                new(CodeSeparator + diagnostic.Code, DiagnosticStyle.Code),
            ]),
            new([new($"{gutter} |", DiagnosticStyle.Gutter)]),
        };

        // The places in the order of their lines: the second one is marked with `-` and its label, under its own line,
        // or under the line of the first when both show the same part of it.
        var places = new List<(Excerpt Place, bool First)> { (main, true) };
        if (second is { } other)
            places.Insert(
                other.Line < main.Line || other.Line == main.Line && other.Column < main.Column ? 0 : 1,
                (other, false)
            );
        Excerpt? previous = null;
        foreach (var (place, first) in places)
        {
            if (place.Line != previous?.Line || place.Text != previous?.Text)
            {
                if (previous is { } before && place.Line > before.Line + 1)
                    lines.Add(new([new("...", DiagnosticStyle.Gutter)]));
                lines.Add(
                    new([
                        new($"{place.Number.PadLeft(width)} | ", DiagnosticStyle.Gutter),
                        new(place.Text, DiagnosticStyle.Plain),
                    ])
                );
            }
            var marks = new string(' ', place.Indent) + new string(first ? '^' : '-', place.Marks);
            var placeLabel = first ? null : Messages.FormatPart(diagnostic.Message, "label", culture, diagnostic.Arguments);
            lines.Add(
                new([
                    new($"{gutter} | ", DiagnosticStyle.Gutter),
                    new(placeLabel is null ? marks : $"{marks} {placeLabel}", first ? style : DiagnosticStyle.Gutter),
                ])
            );
            previous = place;
        }

        if (Messages.FormatPart(diagnostic.Message, "help", culture, diagnostic.Arguments) is { } help)
            lines.Add(Note(gutter, MessageId.DiagnosticHelp, "help", help, culture));
        if (Messages.FormatPart(diagnostic.Message, "note", culture, diagnostic.Arguments) is { } note)
            lines.Add(Note(gutter, MessageId.DiagnosticNote, "note", note, culture));
        if (sameOnLines.Length > 0)
        {
            var same = Languages.Format(
                Messages.Template(MessageId.RepeatedOnLines, culture),
                culture,
                ("severity", new MessageKey(error ? "error" : "warning")),
                ("count", sameOnLines.Length),
                ("lines", LineList(sameOnLines, culture))
            );
            lines.Add(Note(gutter, MessageId.DiagnosticNote, "note", same, culture));
        }
        return [.. lines];
    }

    // The first line numbers of a list, joined by the templates of the language, then a mark when it goes on.
    static string LineList(int[] numbers, CultureInfo culture)
    {
        var list = numbers[0].ToString(CultureInfo.InvariantCulture);
        foreach (var number in numbers.Skip(1).Take(ListedLines - 1))
            list = Languages.Format(
                Messages.Template(MessageId.LineListNext, culture),
                culture,
                ("lines", list),
                ("line", number)
            );
        return numbers.Length > ListedLines
            ? Languages.Format(Messages.Template(MessageId.LineListMore, culture), culture, ("lines", list))
            : list;
    }

    // `  = help: text`, the `=` under the bars of the gutter.
    static DiagnosticLine Note(string gutter, MessageId template, string hole, string text, CultureInfo culture) =>
        new([
            new($"{gutter} = ", DiagnosticStyle.Gutter),
            .. Languages
                .FormatParts(Messages.Template(template, culture), culture, (hole, text))
                .Select(part => new DiagnosticPiece(
                    part.Text,
                    part.Hole is null ? DiagnosticStyle.Gutter : DiagnosticStyle.Note
                )),
        ]);

    /// <summary>The layout of <see cref="Layout(Diagnostic, string, string, CultureInfo?)"/> as plain text, one line break after each line.</summary>
    /// <param name="diagnostic">A diagnostic of <paramref name="text"/>.</param>
    /// <param name="text">The source the diagnostic was found in.</param>
    /// <param name="path">The path to show, as the user typed it.</param>
    /// <param name="culture">The language of the message; the current UI language when null.</param>
    /// <returns>The lines of the diagnostic.</returns>
    /// <example>
    /// <code>
    /// var source = "fn main()\n    total: int = 0\n";
    /// var diagnostic = SyntaxTree.Parse(source).Diagnostics[0];
    /// Console.Write(DiagnosticFormatter.Format(diagnostic, source, "main.race", CultureInfo.GetCultureInfo("en")));
    /// // error[invalid-declaration]: Race declares a name with `is`, not `=`
    /// //  --> main.race:2:16  3014
    /// </code>
    /// </example>
    public static string Format(Diagnostic diagnostic, string text, string path, CultureInfo? culture = null) =>
        string.Concat(Layout(diagnostic, text, path, culture).Select(line => line + "\n"));

    /// <summary>
    /// The layout of the diagnostics of a text as plain text, as <c>tests/errors</c> freezes it: each message shown once,
    /// a blank line between two.
    /// </summary>
    /// <param name="diagnostics">The diagnostics of <paramref name="text"/>, in the order of their places.</param>
    /// <param name="text">The source the diagnostics were found in.</param>
    /// <param name="path">The path to show, as the user typed it.</param>
    /// <param name="culture">The language of the messages; the current UI language when null.</param>
    public static string Format(IEnumerable<Diagnostic> diagnostics, string text, string path, CultureInfo? culture = null) =>
        string.Join(
            "\n",
            Layout(diagnostics, text, path, culture).Select(lines => string.Concat(lines.Select(line => line + "\n")))
        );
}
