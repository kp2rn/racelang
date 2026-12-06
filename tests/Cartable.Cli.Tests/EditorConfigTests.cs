using System.Runtime.Versioning;
using Cartable.Cli.Localization;
using Cartable.Cli.Settings;
using Cartable.Syntax;
using Xunit;

namespace Cartable.Cli.Tests;

/// <summary>
/// The settings of cartable fmt, from .editorconfig files read as EditorConfig reads them (its specification): the globs
/// of sections, checked on cases of the core tests of EditorConfig; the lines of a file; the lookup up to a root; and the
/// keys that Cartable takes or refuses, a refusal leaving the files it governs unchanged.
/// </summary>
public sealed class EditorConfigTests : CartableRunner
{
    // From the glob tests of editorconfig-core-test: a section, the paths below its folder that it matches, and others.
    [Theory]
    [InlineData("a*e.c", "ace.c abcde.c sub/ace.c", "a/e.c")]
    [InlineData("fil?.c", "file.c", "fil.c filee.c fil/.c")]
    [InlineData("a**z.c", "a/z.c amnz.c am/nz.c a/mnz.c amn/z.c a/mn/z.c", "z.c")]
    [InlineData("b/**z.c", "b/z.c b/mnz.c b/mn/z.c", "bmnz.c sub/b/z.c")]
    [InlineData("c**/z.c", "c/z.c cmn/z.c c/mn/z.c", "cmnz.c")]
    [InlineData("d/**/z.c", "d/z.c d/mn/z.c", "d/mnz.c dmn/z.c")]
    [InlineData("[ab].a", "a.a b.a", "c.a")]
    [InlineData("[!ab].b", "c.b", "a.b b.b")]
    [InlineData("[d-g].c", "f.c", "h.c")]
    [InlineData("[!d-g].d", "h.d", "f.d")]
    [InlineData("[bcd-g].e", "e.e", "a.e")]
    [InlineData("[-ab].f", "-.f", "c.f")]
    [InlineData(@"[\]ab].g", "].g", "c.g")]
    [InlineData("[ab]].g", "b].g", "b.g")]
    [InlineData(@"[!\]ab].g", "c.g", "].g")]
    [InlineData("[!ab]].g", "c].g", "a].g")]
    [InlineData("ab[e/]cd.i", "ab[e/]cd.i", "abecd.i")]
    [InlineData("ab[/c", "ab[/c", "abc")]
    [InlineData("*.{py,js}", "a.py a.js", "a.c")]
    [InlineData("{single}.b", "{single}.b", "single.b")]
    [InlineData("{}.c", "{}.c", ".c")]
    [InlineData("a{b,c,}.d", "ab.d ac.d a.d", "ad.d")]
    [InlineData("{word,{also},this}.g", "word.g {also}.g this.g", "also.g")]
    [InlineData("{},b}.h", "{},b}.h", "b.h")]
    [InlineData("{{,b,c{d}.i", "{{,b,c{d}.i", "b.i")]
    [InlineData(@"{a\,b,cd}", "a,b cd", "a")]
    [InlineData(@"{e,\},f}", "e } f", "g")]
    [InlineData("{3..120}", "3 15 60 120", "1 121 060 5a")]
    [InlineData("{-5..-1}", "-3", "3")]
    [InlineData("{aardvark..antelope}", "{aardvark..antelope}", "aardvark")]
    [InlineData("path/separator", "path/separator", "sub/path/separator")]
    [InlineData("/top/of/path", "top/of/path", "sub/top/of/path")]
    [InlineData(@"windows\separator", "windowsseparator", "windows/separator")]
    [InlineData("*", "main.race src/main.race", "")]
    [InlineData("*.race", "main.race src/deep/main.race", "main.rs main.RACE")]
    [InlineData("Makefile", "Makefile sub/Makefile", "Makefile.am aMakefile")]
    [InlineData("a,b-c!", "a,b-c! x/a,b-c!", "a")]
    [InlineData("src/**.race", "src/main.race src/a/b.race", "main.race lib/src/main.race")]
    [InlineData("[]", "", "a []")]
    public void A_glob_matches_as_in_editorconfig(string section, string matches, string others)
    {
        var glob = Glob.Of(section);
        Assert.All(Split(matches), path => Assert.True(glob.IsMatch(path), $"[{section}] should match {path}"));
        Assert.All(Split(others), path => Assert.False(glob.IsMatch(path), $"[{section}] should not match {path}"));
    }

    static string[] Split(string paths) => paths.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    // The settings of a .race file of the test folder, with these .editorconfig files written first.
    (FormatOptions Options, List<SettingsProblem> Problems) SettingsOf(string race, params (string Path, string Text)[] files)
    {
        foreach (var (path, text) in files)
            Write(path, text);
        return new EditorConfig().For(Write(race, "private const X is 1\n"));
    }

    // A problem in the text of an .editorconfig, an invalid-editorconfig: its file, its line, the text it marks and its
    // message.
    static (string Path, int Line, string Marked, MessageId Message) Seen(SettingsProblem problem)
    {
        var diagnostic = problem.Diagnostic!;
        Assert.Equal(DiagnosticCatalog.InvalidEditorConfig, diagnostic.Descriptor);
        return (
            problem.Path,
            problem.Text[..diagnostic.Span.Start].Count(c => c == '\n') + 1,
            problem.Text.Substring(diagnostic.Span.Start, diagnostic.Span.Length),
            diagnostic.Message
        );
    }

    [Fact]
    public void Without_an_editorconfig_the_defaults_apply()
    {
        var (options, problems) = SettingsOf("main.race");
        Assert.Equal(FormatOptions.Default, options);
        Assert.Empty(problems);
    }

    // The specification lowercases keys, and Cartable reads the values of its keys in any case too. Spaces around keys,
    // values and sections go; a comment takes a line of its own: `;` after a value is part of it.
    [Fact]
    public void Keys_values_comments_and_spaces_read_as_in_editorconfig()
    {
        var (options, problems) = SettingsOf(
            "main.race",
            (".editorconfig", "# a comment\n; another\n\n  [*.race]  \r\n  INDENT_SIZE   =   2  \nMax_Line_Length = OFF\n")
        );
        Assert.Empty(problems);
        Assert.Equal(new FormatOptions { IndentSize = 2, MaxLineLength = null }, options);

        (_, problems) = SettingsOf(
            "other/main.race",
            ("other/.editorconfig", "[*.race]\nmax_line_length = 120 ; not a comment\n")
        );
        Assert.Equal(
            (Path.Combine(Folder, "other", ".editorconfig"), 2, "120 ; not a comment", MessageId.EditorConfigLimit),
            Seen(Assert.Single(problems))
        );
    }

    [Fact]
    public void A_closer_file_and_a_later_section_win()
    {
        var (options, _) = SettingsOf(
            Path.Combine("src", "main.race"),
            (".editorconfig", "[*]\nindent_size = 8\nmax_line_length = 100\n\n[*.race]\nindent_size = 3\n"),
            (Path.Combine("src", ".editorconfig"), "[*.race]\nmax_line_length = 90\n")
        );
        Assert.Equal(new FormatOptions { IndentSize = 3, MaxLineLength = 90 }, options);
    }

    // `root = true` counts before the first section only.
    [Fact]
    public void A_root_file_stops_the_lookup()
    {
        Write(".editorconfig", "[*]\nend_of_line = crlf\n");
        var (options, problems) = SettingsOf(
            Path.Combine("root", "main.race"),
            (Path.Combine("root", ".editorconfig"), "root = TRUE\n\n[*]\nindent_size = 2\n")
        );
        Assert.Equal((2, 0), (options.IndentSize, problems.Count));
        (_, problems) = SettingsOf(
            Path.Combine("late", "main.race"),
            (Path.Combine("late", ".editorconfig"), "[*]\nroot = true\n")
        );
        Assert.Equal(
            (Path.Combine(Folder, ".editorconfig"), 2, "crlf", MessageId.EditorConfigFixed),
            Seen(Assert.Single(problems))
        );
    }

    [Fact]
    public void Unset_gives_the_default_back()
    {
        var (options, problems) = SettingsOf(
            Path.Combine("src", "main.race"),
            (".editorconfig", "[*]\nmax_line_length = 80\nend_of_line = crlf\n"),
            (Path.Combine("src", ".editorconfig"), "[*.race]\nmax_line_length = UNSET\nend_of_line = unset\n")
        );
        Assert.Equal(FormatOptions.Default, options);
        Assert.Empty(problems);
    }

    // A glob with a `/` starts at the folder of its file; one without matches at any depth.
    [Fact]
    public void A_section_with_a_slash_starts_at_its_folder()
    {
        Write(".editorconfig", "[src/*.race]\nindent_size = 2\n");
        Assert.Equal(2, SettingsOf(Path.Combine("src", "main.race")).Options.IndentSize);
        Assert.Equal(4, SettingsOf(Path.Combine("src", "deep", "main.race")).Options.IndentSize);
        Assert.Equal(4, SettingsOf("main.race").Options.IndentSize);
    }

    [Theory]
    [InlineData("indent_style = space")]
    [InlineData("end_of_line = LF")]
    [InlineData("charset = utf-8")]
    [InlineData("insert_final_newline = true")]
    [InlineData("trim_trailing_whitespace = True")]
    [InlineData("indent_size = 16")]
    [InlineData("tab_width = 8")]
    public void A_value_that_cartable_honours_or_a_key_of_another_tool_is_no_problem(string pair) =>
        Assert.Empty(SettingsOf("main.race", (".editorconfig", $"[*.race]\n{pair}\n")).Problems);

    [Fact]
    public void The_limits_take_a_number_or_off() =>
        Assert.Equal(
            new FormatOptions
            {
                MaxLineLength = 100,
                MaxParameters = 3,
                MaxNesting = null,
            },
            SettingsOf(
                "main.race",
                (".editorconfig", "[*.race]\nmax_line_length = 100\ncartable_max_parameters = 3\ncartable_max_nesting = off\n")
            ).Options
        );

    // What a Race file is, and the numbers that Cartable reads: any other value is a problem, marked at its line.
    [Theory]
    [InlineData("indent_style = tab", MessageId.EditorConfigFixed)]
    [InlineData("indent_size = tab", MessageId.EditorConfigIndentSize)]
    [InlineData("indent_size = 0", MessageId.EditorConfigIndentSize)]
    [InlineData("indent_size = 17", MessageId.EditorConfigIndentSize)]
    [InlineData("indent_size = two", MessageId.EditorConfigIndentSize)]
    [InlineData("max_line_length = -1", MessageId.EditorConfigLimit)]
    [InlineData("max_line_length = 1.5", MessageId.EditorConfigLimit)]
    [InlineData("end_of_line = crlf", MessageId.EditorConfigFixed)]
    [InlineData("end_of_line = cr", MessageId.EditorConfigFixed)]
    [InlineData("charset = utf-8-bom", MessageId.EditorConfigFixed)]
    [InlineData("charset = latin1", MessageId.EditorConfigFixed)]
    [InlineData("insert_final_newline = false", MessageId.EditorConfigFixed)]
    [InlineData("trim_trailing_whitespace = false", MessageId.EditorConfigFixed)]
    [InlineData("cartable_max_parameters = many", MessageId.EditorConfigLimit)]
    [InlineData("cartable_max_nesting = 0", MessageId.EditorConfigLimit)]
    public void A_value_that_cartable_cannot_honour_is_a_problem(string pair, MessageId message)
    {
        var path = Write(".editorconfig", $"root = true\n\n[*.race]\n{pair}\n");
        var problem = Assert.Single(SettingsOf("main.race").Problems);
        Assert.Equal((path, 4, pair.Split(" = ")[1], message), Seen(problem));
    }

    // A limit with too many digits for a number is told so; a key with the prefix of Cartable that it does not read is a
    // typo, never ignored, whatever its value, and marked at the key.
    [Theory]
    [InlineData("max_line_length = 2147483648", MessageId.EditorConfigTooLarge, "2147483648")]
    [InlineData("cartable_max_nesting = 99999999999", MessageId.EditorConfigTooLarge, "99999999999")]
    [InlineData("max_line_length = 0", MessageId.EditorConfigLimit, "0")]
    [InlineData("cartable_max_nestng = 3", MessageId.EditorConfigUnknownKey, "cartable_max_nestng")]
    [InlineData("CARTABLE_MAX_NESTNG = unset", MessageId.EditorConfigUnknownKey, "CARTABLE_MAX_NESTNG")]
    public void A_number_too_large_and_an_unknown_key_of_cartable_are_problems(string pair, MessageId message, string marked)
    {
        var path = Write(".editorconfig", $"[*.race]\n{pair}\n");
        Assert.Equal([(path, 2, marked, message)], SettingsOf("main.race").Problems.Select(Seen));
    }

    // A folder gives the same settings whether its files are named or searched. `.EditorConfig` is the .editorconfig
    // where the system reads names in any case, as Windows and macOS do, and another file where it does not.
    [Fact]
    public void A_folder_gives_the_same_settings_whether_its_files_are_named_or_searched()
    {
        Write(Path.Combine("project", ".EditorConfig"), "[*.race]\nindent_size = 2\n");
        var file = Write(Path.Combine("project", "a.race"), "private fn main()\n    pass\n");
        var searched = Cartable("fmt", "--check", Path.Combine(Folder, "project")).Code;
        Assert.Equal(searched, Cartable("fmt", "--check", file).Code);
        Assert.Equal(OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? ExitCode.Failure : ExitCode.Success, searched);
    }

    // A link named .editorconfig is what it leads to, as for the system: a file, read through it, or no .editorconfig when
    // it leads nowhere or to a folder. Named or searched, the folder gives the same settings: two spaces from the file
    // make `a.race` one to format.
    [Theory]
    [InlineData("a file", ExitCode.Failure)]
    [InlineData("nothing", ExitCode.Success)]
    [InlineData("a folder", ExitCode.Success)]
    public void A_link_named_editorconfig_is_what_it_leads_to(string target, int code)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Links need Unix: Windows asks for rights to link.");
        var to = Path.Combine(Folder, "target");
        if (target == "a file")
            File.WriteAllText(to, "[*.race]\nindent_size = 2\n");
        else if (target == "a folder")
            Directory.CreateDirectory(to);
        File.CreateSymbolicLink(Path.Combine(Folder, ".editorconfig"), to);
        var file = Write("a.race", "private fn main()\n    pass\n");
        Assert.Equal(code, Cartable("fmt", "--check", Folder).Code);
        Assert.Equal(code, Cartable("fmt", "--check", file).Code);
    }

    // A folder named .editorconfig holds no settings, named or searched.
    [Fact]
    public void A_folder_named_editorconfig_is_no_editorconfig()
    {
        Directory.CreateDirectory(Path.Combine(Folder, ".editorconfig"));
        var file = Write("a.race", "private fn main()\n    pass\n");
        Assert.Equal(ExitCode.Success, Cartable("fmt", "--check", Folder).Code);
        Assert.Equal(ExitCode.Success, Cartable("fmt", "--check", file).Code);
    }

    // An .editorconfig that the user may not read can hold settings: named or searched, its files stay as they are.
    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void An_editorconfig_without_the_right_to_read_is_a_problem()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "File modes need Unix.");
        var path = Write(".editorconfig", "[*.race]\nindent_size = 2\n");
        File.SetUnixFileMode(path, UnixFileMode.None);
        Assert.SkipWhen(CanRead(path), "This user reads every file, as root does.");
        var file = Write("a.race", "private fn main()\n    pass\n");
        foreach (var named in (string[])[Folder, file])
        {
            var (code, _, error) = Cartable("fmt", "--check", named);
            Assert.Equal(ExitCode.Failure, code);
            Assert.StartsWith($"error[file-access]: cannot read {path}: access is denied", error);
        }
    }

    static bool CanRead(string path)
    {
        try
        {
            File.ReadAllBytes(path);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    // What the line meant to set is unknown, so no file below it is formatted. The line is marked without the spaces
    // around it.
    [Fact]
    public void A_line_that_is_no_section_pair_or_comment_is_a_problem()
    {
        var path = Write(".editorconfig", "[*.cs]\n  indent_size 2 \r\n");
        Assert.Equal([(path, 2, "indent_size 2", MessageId.EditorConfigLine)], SettingsOf("main.race").Problems.Select(Seen));
    }

    // A file that cannot be read is a file-access or a file-not-utf8, as a source would be.
    [Fact]
    public void An_editorconfig_that_is_not_utf8_is_a_problem()
    {
        var path = Path.Combine(Folder, ".editorconfig");
        File.WriteAllBytes(path, [.. "# d"u8, 0xE9, .. "part\n"u8]);
        Assert.Equal(
            [new SettingsProblem(path, "", null, (DiagnosticCatalog.FileNotUtf8, UiText.SettingsNotUtf8))],
            SettingsOf("main.race").Problems
        );
    }

    // Another process holds the .editorconfig: what it sets is unknown, so the files it governs stay as they are.
    [Fact]
    public void An_editorconfig_that_cannot_be_read_is_a_problem()
    {
        var path = Write(".editorconfig", "[*.race]\nindent_size = 2\n");
        var file = Write("main.race", "private fn  main( )\n    pass\n");
        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var (code, output, error) = Cartable("fmt", Folder);
            Assert.Equal(ExitCode.Failure, code);
            Assert.StartsWith($"error[file-access]: cannot read {path}: ", error);
            Assert.Contains("1 file left unchanged by its .editorconfig", output);
        }
        Assert.Equal("private fn  main( )\n    pass\n", File.ReadAllText(file));
    }

    // Each .race file has the settings of its folder: two spaces here, no limit of width there.
    [Fact]
    public void Cartable_fmt_formats_each_file_with_its_settings()
    {
        Write(".editorconfig", "[*.race]\nindent_size = 2\n\n[wide/*.race]\nmax_line_length = off\n");
        var main = Write("main.race", "private fn main()\n    pass\n");
        var call = $"    show({string.Join(", ", Enumerable.Repeat("value", 30))})\n";
        var wide = Write(Path.Combine("wide", "main.race"), "private fn main()\n" + call);
        Assert.Equal(ExitCode.Success, Cartable("fmt", Folder).Code);
        Assert.Equal("private fn main()\n  pass\n", File.ReadAllText(main));
        Assert.Equal("private fn main()\n" + call[2..], File.ReadAllText(wide));
    }

    // A problem leaves every file it governs unchanged, and shows once; a section for other files is no problem of a
    // .race file.
    [Fact]
    public void A_problem_leaves_the_files_it_governs_unchanged_and_shows_once()
    {
        Write(".editorconfig", "[*.cs]\nend_of_line = crlf\n");
        Write(Path.Combine("crlf", ".editorconfig"), "[*]\nend_of_line = crlf\n");
        string[] files =
        [
            .. "ab".Select(name => Write(Path.Combine("crlf", $"{name}.race"), "private fn  main( )\n    pass\n")),
        ];
        var other = Write("other.race", "private fn  main( )\n    pass\n");
        var (code, output, error) = Cartable("fmt", Folder);
        Assert.Equal(ExitCode.Failure, code);
        Assert.StartsWith(
            "error[invalid-editorconfig]: a Race file takes `end_of_line = lf`, not `crlf`\n"
                + $" --> {Path.Combine(Folder, "crlf", ".editorconfig")}:2:15  2003\n",
            error
        );
        Assert.Single(error.Split('\n'), line => line.StartsWith("error[", StringComparison.Ordinal));
        Assert.Contains("2 files left unchanged by their .editorconfig, 1 file formatted", output);
        Assert.All(files, file => Assert.Equal("private fn  main( )\n    pass\n", File.ReadAllText(file)));
        Assert.Equal("private fn main()\n    pass\n", File.ReadAllText(other));
    }
}
