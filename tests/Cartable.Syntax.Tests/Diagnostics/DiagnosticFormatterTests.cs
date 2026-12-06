using System.Collections.Immutable;
using System.Globalization;
using Cartable.Tests;
using Xunit;

namespace Cartable.Syntax.Tests;

/// <summary>
/// Freezes how a diagnostic is laid out at the edges of a source: line endings, tabs, the end of the file, a span that
/// runs past its line, and characters wider than one column. The cases are in
/// tests/Cartable.Syntax.Tests/Expected/diagnostic-layouts.txt, which <c>just update-expected</c> rewrites.
/// </summary>
public sealed class DiagnosticFormatterTests
{
    static readonly (string Name, string Source)[] Cases =
    [
        ("CRLF line endings", "private fn main()\r\n    x: int = 1\r\n"),
        ("a tab in the indentation", "private fn main()\n\tpass\n"),
        ("an error at the end of the file", "private fn main()\n    print(1"),
        ("a declaration cut short", "private fn"),
        ("a span longer than its line", "private fn main()\n    x is \"\"\"\n    text\n"),
        ("characters two columns wide before the error", "private fn main()\n    print(\"日本語\" 1)\n"),
        ("a combining accent before the error", "private fn main()\n    print(\"café\" 1)\n"),
        ("a character that changes the direction of the text", "private fn main()\n    x is 1 // \u202Eevil\u202C\n"),
        ("a carriage return alone", "private fn main()\n    x is 1\r    y is 2\n"),
        (
            "terminal controls, in the line and in the message",
            "private fn main()\n    x is 1 '\u001b'\n    \u001b]0;title\u0007\n"
        ),
        ("long lines, shown around the error", $"private const X is {Sum(60)};{Sum(60)}\nprivate const Y is {Sum(60)};\n"),
        ("a long line cut between the two halves of a character", $"private const X is \"{Faces(100)}\"; \"{Faces(100)}\"\n"),
    ];

    static string Sum(int terms) => string.Join(" + ", Enumerable.Repeat("1", terms));

    // U+1F600, two UTF-16 code units, which the window cuts after its first at its start and its end.
    static string Faces(int count) => string.Concat(Enumerable.Repeat("😀", count));

    [Fact]
    public void Layouts_at_the_edges_of_a_source()
    {
        var text = new System.Text.StringBuilder();
        foreach (var (name, source) in Cases)
        {
            text.Append(CultureInfo.InvariantCulture, $"=== {name}\n");
            foreach (var diagnostic in SyntaxTree.Parse(source).Diagnostics)
                text.Append(DiagnosticFormatter.Format(diagnostic, source, "main.race", CultureInfo.GetCultureInfo("en")));
            text.Append('\n');
        }
        Expected.Match(Path.Combine("tests", "Cartable.Syntax.Tests", "Expected", "diagnostic-layouts.txt"), text.ToString());
    }

    // The slug and the message, then the place, `path:line:column` counted from 1, and the code; the source line marked
    // below, then what to write and why, each on a line of its own.
    [Fact]
    public void A_diagnostic_says_what_is_wrong_where_then_what_to_write_and_why()
    {
        const string source = "fn main()\n    total: int = 0\n";
        var diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);
        Assert.Equal(
            [
                "error[invalid-declaration]: Race declares a name with `is`, not `=`",
                $" --> main.race:2:16  {DiagnosticCatalog.InvalidDeclaration.Code}",
                "  |",
                "2 |     total: int = 0",
                "  |                ^",
                "  = help: write `total: int is 0`",
                "  = note: `=` changes the value of a name declared with `mut`",
            ],
            DiagnosticFormatter
                .Layout(diagnostic, source, "main.race", CultureInfo.GetCultureInfo("en"))
                .Select(line => line.ToString())
        );
    }

    // A second place has its own line, marked with `-` and its label; lines between the two places are cut.
    [Fact]
    public void A_second_place_is_marked_with_its_label()
    {
        const string source = "fn main()\n    total is sum([1, 2, 3]\n        + 4\n\n    average is total / 3\n";
        var diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);
        Assert.Equal(
            [
                "error[unclosed-bracket]: this `(` is never closed",
                $" --> main.race:2:17  {DiagnosticCatalog.UnclosedBracket.Code}",
                "  |",
                "2 |     total is sum([1, 2, 3]",
                "  |                 ^",
                "...",
                "5 |     average is total / 3",
                "  |     ------- `)` is missing before this",
                "  = help: add `)` where the expression ends",
            ],
            DiagnosticFormatter
                .Layout(diagnostic, source, "main.race", CultureInfo.GetCultureInfo("en"))
                .Select(line => line.ToString())
        );
    }

    static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");

    static string[] Lines(Diagnostic diagnostic, string source) =>
        [.. DiagnosticFormatter.Layout(diagnostic, source, "main.race", English).Select(line => line.ToString())];

    static Diagnostic Bracket(int open, int closedAt) =>
        new(
            DiagnosticCatalog.UnclosedBracket,
            MessageId.UnclosedBracket,
            [("open", "("), ("close", ")")],
            new TextSpan(open, 1),
            new TextSpan(closedAt, 1)
        );

    // A second place before the first is shown first, in the order of the lines.
    [Fact]
    public void A_second_place_before_the_first_comes_first()
    {
        const string source = "a is f(\n\nb is 2\n";
        Assert.Equal(
            ["1 | a is f(", "  |       - `)` is missing before this", "...", "3 | b is 2", "  | ^"],
            Lines(Bracket(source.IndexOf('b'), source.IndexOf('(')), source)[3..^1]
        );
    }

    // Two places on one short line share it: the line once, then the marks of each.
    [Fact]
    public void Two_places_on_one_line_show_it_once()
    {
        const string source = "a is f(1 b is 2\n";
        Assert.Equal(
            ["1 | a is f(1 b is 2", "  |       ^", "  |          - `)` is missing before this"],
            Lines(Bracket(source.IndexOf('('), source.IndexOf('b')), source)[3..^1]
        );
    }

    // On a line longer than the window, each place shows the part of the line around it, marked under its character.
    [Fact]
    public void Two_places_far_apart_on_a_long_line_show_a_part_each()
    {
        var source = "a is f(" + new string('1', 320) + " b is 2\n";
        var lines = Lines(Bracket(source.IndexOf('('), source.IndexOf('b')), source);
        var marked = lines
            .Select((line, i) => (line, i))
            .Where(pair => pair.line.StartsWith("  | ", StringComparison.Ordinal) && pair.line.Trim(' ', '|').Length > 0)
            .Select(pair => lines[pair.i - 1][pair.line.IndexOfAny(['^', '-'])]);
        Assert.Equal(['(', 'b'], marked);
    }

    // A warning is labelled as one, in its color, and so is the note of its repeats.
    [Fact]
    public void A_warning_is_labelled_as_one()
    {
        var warning = new DiagnosticDescriptor(
            new DiagnosticCategory(0xA, "style"),
            1,
            "some-style",
            DiagnosticSeverity.Warning
        );
        const string source = "a is 1;\nb is 2;\n";
        Diagnostic At(int place) => new(warning, MessageId.NoSemicolon, [("character", "`;`")], new TextSpan(place, 1));
        var lines = DiagnosticFormatter.Layout([At(6), At(14)], source, "main.race", English).Single();
        Assert.Equal("warning[some-style]: Race has no `;`", lines[0].ToString());
        Assert.Equal(DiagnosticStyle.Warning, lines[0].Pieces[0].Style);
        Assert.Equal(DiagnosticStyle.Warning, lines[4].Pieces[1].Style);
        Assert.Equal("  = note: the same warning on line 2", lines[^1].ToString());
    }

    // The note of a repeat names each other line once, never the line shown; repeats on that line alone need none.
    [Fact]
    public void A_repeat_names_each_other_line_once()
    {
        const string source = "a is 1;;\nb is 2;\n";
        Diagnostic At(int place) =>
            new(DiagnosticCatalog.UnexpectedCharacter, MessageId.NoSemicolon, [("character", "`;`")], new TextSpan(place, 1));
        Assert.Equal(
            "  = note: the same error on line 2",
            DiagnosticFormatter.Layout([At(6), At(7), At(15)], source, "main.race", English).Single()[^1].ToString()
        );
        Assert.Equal(
            "  = note: a statement ends with its line",
            DiagnosticFormatter.Layout([At(6), At(7)], source, "main.race", English).Single()[^1].ToString()
        );
    }

    // Diagnostics with a second place are never folded: each second place differs.
    [Fact]
    public void Diagnostics_with_a_second_place_are_all_shown()
    {
        const string source = "fn main()\n    a is f(1\n    b is 2\n    c is g(3\n    d is 4\n";
        var diagnostics = SyntaxTree.Parse(source).Diagnostics;
        Assert.Equal(2, diagnostics.Length);
        Assert.Equal(2, DiagnosticFormatter.Layout(diagnostics, source, "main.race", English).Length);
    }

    // A limit lays out the first messages only, and counts the diagnostics of the others: a repeat folds into its first
    // message, and each of its places counts, as the summary counts them.
    [Fact]
    public void A_limit_lays_out_the_first_messages_and_counts_the_diagnostics_of_the_others()
    {
        const string source = "private fn main()\n    a is 1 2\n    b is 1;\n    c is 1;\n    d is 1 3\n";
        var diagnostics = SyntaxTree.Parse(source).Diagnostics;
        var (shown, hidden) = DiagnosticFormatter.Layout(diagnostics, source, "main.race", English, 1);
        Assert.Equal((1, 3), (shown.Length, hidden));
        static string Text(ImmutableArray<DiagnosticLine> lines) => string.Join("\n", lines);
        Assert.Equal(
            DiagnosticFormatter.Layout(diagnostics, source, "main.race", English)[..1].Select(Text),
            shown.Select(Text)
        );
    }

    // The marks count columns on screen, not UTF-16 code units: a character two columns wide takes two.
    [Fact]
    public void A_wide_character_is_marked_by_two_carets()
    {
        const string source = "private fn main()\n    x is 1 、\n";
        var diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);
        Assert.Equal("  |            ^^", DiagnosticFormatter.Layout(diagnostic, source, "main.race")[4].ToString());
    }
}
