using System.Globalization;
using System.Text.RegularExpressions;
using Cartable.Syntax;
using Cartable.Tests;
using Xunit;

namespace Cartable.Cli.Tests;

/// <summary>
/// Freezes the whole output of the cartable command in every language: the help, the usage errors and the report of
/// cartable fmt, with the exit code. Each case is a file of tests/Cartable.Cli.Tests/Expected/, which
/// <c>just update-expected</c> rewrites. The version, the temporary folder and the time a run took are masked.
/// </summary>
public sealed partial class OutputTests : CartableRunner
{
    // Every language, and the two pseudo-languages: accented, a text that is not a resource shows plain;
    // right to left, every value is isolated.
    public static TheoryData<string> Cultures() =>
        new(Languages.Supported.Append(Languages.Accented).Append(Languages.RightToLeft).Select(language => language.Name));

    [Theory]
    [MemberData(nameof(Cultures))]
    public void Help(string language) => Snapshot($"help.{language}", language, "--help");

    [Theory]
    [MemberData(nameof(Cultures))]
    public void Help_of_fmt(string language) => Snapshot($"fmt-help.{language}", language, "fmt", "--help");

    [Theory]
    [MemberData(nameof(Cultures))]
    public void Usage_errors(string language) =>
        Snapshot(
            $"usage-errors.{language}",
            language,
            [],
            ["build"],
            ["fmt", "--fix"],
            ["fmt", "missing.race"],
            ["--lang", "de"],
            ["fmt", "--lang"]
        );

    // An entry by its name, with its examples, one by its code in lower case, and a code that is not one.
    [Theory]
    [MemberData(nameof(Cultures))]
    public void Explain(string language) =>
        Snapshot(
            $"explain.{language}",
            language,
            ["explain", "invalid-declaration"],
            ["explain", DiagnosticCatalog.InternalError.Code.ToLowerInvariant()],
            ["explain", "0000"]
        );

    // A canonical file, one that is not, and one with an error: checked, then formatted.
    [Theory]
    [MemberData(nameof(Cultures))]
    public void Fmt_report(string language)
    {
        Write("ok.race", "private fn main()\n    pass\n");
        Write("messy.race", "private fn  main( )\n    print( 1 )\n");
        Write("broken.race", "private fn main()\n    total: int = 0\n");
        Snapshot($"fmt-report.{language}", language, ["fmt", "--check", Folder], ["fmt", Folder], ["fmt", Folder]);
    }

    // Under limits small enough for short lines: a formatted file that goes over two, one to format that goes over the
    // third, and one with an error. --check shows the warnings of the formatted file only, and the error alone of the
    // other; fmt formats, shows the warnings of the two files and succeeds; --check then fails on the warnings alone.
    [Theory]
    [MemberData(nameof(Cultures))]
    public void Fmt_findings(string language)
    {
        Write(".editorconfig", "[*.race]\nmax_line_length = 40\ncartable_max_parameters = 2\ncartable_max_nesting = 2\n");
        var wide = Write(
            "wide.race",
            "private fn main()\n    if ready\n        if done\n            if late\n"
                + "                print(\"this text is longer than forty columns\")\n"
        );
        var messy = Write("messy.race", "private fn  f(a: int, b: int, c: int)\n    pass\n");
        Write("broken.race", "private fn main()\n    total: int = 0\n");
        Snapshot(
            $"fmt-findings.{language}",
            language,
            ["fmt", "--check", Folder],
            ["fmt", messy, wide],
            ["fmt", "--check", messy, wide]
        );
    }

    // An .editorconfig with a value of each key that a Race file cannot follow, a number too large and a key of Cartable
    // that it does not read, and one with a line of no kind below it: the files they govern stay as they are.
    [Theory]
    [MemberData(nameof(Cultures))]
    public void Fmt_settings_report(string language)
    {
        Write(
            ".editorconfig",
            "[*.race]\nindent_style = tab\nindent_size = 40\nmax_line_length = wide\nend_of_line = crlf\ncharset = latin1\n"
                + "insert_final_newline = false\ntrim_trailing_whitespace = false\ncartable_max_parameters = many\n"
                + "cartable_max_nesting = 99999999999\ncartable_max_depth = 3\n"
        );
        Write("main.race", "private fn main()\n    pass\n");
        Write(Path.Combine("broken", ".editorconfig"), "[*.race\n");
        Write(Path.Combine("broken", "main.race"), "private fn main()\n    pass\n");
        Snapshot($"fmt-settings.{language}", language, ["fmt", Folder]);
    }

    void Snapshot(string name, string language, params string[] args) => Snapshot(name, language, [args]);

    void Snapshot(string name, string language, params string[][] runs)
    {
        var text = new System.Text.StringBuilder();
        foreach (var args in runs)
        {
            var (code, output, error) = CartableOn(CultureInfo.GetCultureInfo(language), args);
            text.Append(
                CultureInfo.InvariantCulture,
                $"$ {string.Join(" ", ["cartable", .. args])}\nexit {code}\n--- stdout\n{output}--- stderr\n{error}\n"
            );
        }
        Expected.Match(Path.Combine("tests", "Cartable.Cli.Tests", "Expected", name + ".txt"), Mask(text.ToString()));
    }

    string Mask(string text)
    {
        text = text.Replace(Folder, "<folder>").Replace('\\', '/');
        text = Version().Replace(text, "<version>");
        // FSI and PDI are invisible: shown by name, so that the files of the repository hold no direction character.
        return Time().Replace(text, "(<time>)").Replace("\u2068", "<FSI>").Replace("\u2069", "<PDI>");
    }

    // `0.1.0-alpha.1 (debug, 1a2b3c4)`, the version of the build.
    [GeneratedRegex(@"\d+\.\d+\.\d+(-[0-9A-Za-z.]+)? \([^)]*\)")]
    private static partial Regex Version();

    // `(0.18s)` in English, `(0,18 s)` in French, `(0.18š)` accented, with FSI and PDI around the number right to left.
    [GeneratedRegex(@"\(\u2068?\d+[.,\u066B]\d+\u2069? ?[sš]\)")]
    private static partial Regex Time();
}
