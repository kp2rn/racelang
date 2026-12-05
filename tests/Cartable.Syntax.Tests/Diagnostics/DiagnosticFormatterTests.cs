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

    // The marks count columns on screen, not UTF-16 code units: a character two columns wide takes two.
    [Fact]
    public void A_wide_character_is_marked_by_two_carets()
    {
        const string source = "private fn main()\n    x is 1 、\n";
        var diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);
        Assert.Equal("  |            ^^", DiagnosticFormatter.Layout(diagnostic, source, "main.race")[4].ToString());
    }
}
