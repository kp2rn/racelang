using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using Cartable.Syntax;
using Xunit;

namespace Cartable.Cli.Tests;

public sealed class FmtCommandTests : CartableRunner
{
    [Fact]
    public void Fmt_rewrites_a_file_in_place_then_check_passes()
    {
        var file = Write("main.race", "private fn  main( )\n  print( 1 )\n");
        var (code, output, _) = Cartable("fmt", Folder);
        Assert.Equal(ExitCode.Success, code);
        Assert.Equal("private fn main()\n    print(1)\n", File.ReadAllText(file));
        Assert.Equal([file], Directory.GetFiles(Folder)); // the temporary file of the rewrite is gone
        Assert.Contains("formatted      " + file, output);
        Assert.Contains("1 file formatted", output);

        (code, output, _) = Cartable("fmt", "--check", Folder);
        Assert.Equal(ExitCode.Success, code);
        Assert.Contains("ok: 1 file already formatted", output);
    }

    [Fact]
    public void A_folder_gives_race_files_in_any_case()
    {
        var file = Write("UPPER.RACE", "private fn  main( )\n    pass\n");
        Assert.Equal(ExitCode.Success, Cartable("fmt", Folder).Code);
        Assert.Equal("private fn main()\n    pass\n", File.ReadAllText(file));
    }

    [Fact]
    public void A_file_named_in_any_case_is_formatted()
    {
        var file = Write("MAIN.RACE", "private fn  main( )\n    pass\n");
        Assert.Equal(ExitCode.Success, Cartable("fmt", file).Code);
        Assert.Equal("private fn main()\n    pass\n", File.ReadAllText(file));
    }

    // A file named twice is one file: it is formatted and counted once.
    [Fact]
    public void A_file_named_twice_is_formatted_once()
    {
        var file = Write("main.race", "private fn  main( )\n    pass\n");
        var (code, output, _) = Cartable("fmt", file, file);
        Assert.Equal(ExitCode.Success, code);
        Assert.StartsWith($"  formatted      {file}\nok: 1 file formatted (", output);
    }

    [Fact]
    public void The_rewrite_leaves_other_files_alone()
    {
        var file = Write("main.race", "private fn  main( )\n    pass\n");
        var neighbor = Write("main.race.fmt.tmp", "a file of the user\n");
        Assert.Equal(ExitCode.Success, Cartable("fmt", file).Code);
        Assert.Equal("a file of the user\n", File.ReadAllText(neighbor));
        Assert.Equal(2, Directory.GetFiles(Folder).Length);
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void A_link_is_formatted_through_and_permissions_are_kept()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Links and file modes need Unix: Windows asks for rights to link.");
        var file = Write("real.race", "private fn  main( )\n    pass\n");
        File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var link = Path.Combine(Folder, "link.race");
        File.CreateSymbolicLink(link, file);

        Assert.Equal(ExitCode.Success, Cartable("fmt", link).Code);
        Assert.Equal("private fn main()\n    pass\n", File.ReadAllText(file));
        Assert.NotNull(new FileInfo(link).LinkTarget);
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(file));
    }

    // A link to a folder can lead outside the folder given, or back into it, which would never end: it is not followed.
    [Fact]
    public void A_link_to_a_folder_is_not_followed()
    {
        var outside = Write(Path.Combine("outside", "other.race"), "private fn  main( )\n    pass\n");
        var project = Path.GetDirectoryName(Write(Path.Combine("project", "main.race"), "private fn main()\n    pass\n"))!;
        string[] links = [Path.Combine(project, "vendor"), Path.Combine(project, "loop")];
        LinkFolder(links[0], Path.GetDirectoryName(outside)!);
        LinkFolder(links[1], project);
        try
        {
            var (code, output, _) = Cartable("fmt", project);
            Assert.Equal(ExitCode.Success, code);
            Assert.Contains("ok: 1 file already formatted", output);
            Assert.Equal("private fn  main( )\n    pass\n", File.ReadAllText(outside));
        }
        finally
        {
            // One by one: deleting a folder that holds a junction asks for rights to remove it.
            foreach (var link in links)
                Directory.Delete(link);
        }
    }

    // A junction on Windows, which needs no rights, as users make them; a symbolic link elsewhere.
    static void LinkFolder(string link, string target)
    {
        if (OperatingSystem.IsWindows())
            Process
                .Start(new ProcessStartInfo("cmd", ["/c", "mklink", "/J", link, target]) { RedirectStandardOutput = true })!
                .WaitForExit();
        else
            Directory.CreateSymbolicLink(link, target);
        Assert.NotNull(new DirectoryInfo(link).LinkTarget);
    }

    [Fact]
    public void Check_reports_a_file_that_is_not_formatted_and_changes_nothing()
    {
        var file = Write("main.race", "private fn  main( )\n    pass\n");
        var (code, output, _) = Cartable("fmt", "--check", file);
        Assert.Equal(ExitCode.Failure, code);
        Assert.Contains("not formatted  " + file, output);
        Assert.Contains("Run cartable fmt to format it.", output);
        Assert.Equal("private fn  main( )\n    pass\n", File.ReadAllText(file));
    }

    // The command line prints exactly the layout that tests/errors freezes.
    [Fact]
    public void A_file_with_errors_prints_them_and_is_left_alone()
    {
        const string source = "private fn main()\n    x: int = 1\n";
        var file = Write("main.race", source);
        var (code, output, error) = Cartable("fmt", file);
        Assert.Equal(ExitCode.Failure, code);
        var diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);
        Assert.Equal("invalid-declaration", diagnostic.Slug);
        Assert.Equal(DiagnosticFormatter.Format(diagnostic, source, file) + "\n", error);
        Assert.Contains("1 file with errors left unchanged", output);
        Assert.Equal(source, File.ReadAllText(file));
    }

    // The hint names the first error that teaches a rule: `unexpected-token` names none, and alone it gives no hint.
    [Fact]
    public void The_hint_explains_the_first_error_that_teaches_a_rule()
    {
        var file = Write("main.race", "private fn main()\n    x is 1 2\n    y: int = 2\n");
        Assert.Contains("cartable explain invalid-declaration", Cartable("fmt", file).Output);
        Write("main.race", "private fn main()\n    x is 1 2\n");
        Assert.DoesNotContain("cartable explain", Cartable("fmt", file).Output);
    }

    // A file or a pipe is never wrapped: a source line of 1,617 columns shows as its window, and a message that quotes
    // a call of 1,200 columns is one line.
    [Theory]
    [InlineData("private const X is {0};\n", 400)]
    [InlineData("private fn f()\n    ratio is float({0})\n", 300)]
    public void An_error_prints_its_layout_however_long_its_lines(string shape, int terms)
    {
        var source = string.Format(CultureInfo.InvariantCulture, shape, string.Join(" + ", Enumerable.Repeat("1", terms)));
        var file = Write("main.race", source);
        var diagnostic = Assert.Single(SyntaxTree.Parse(source).Diagnostics);
        Assert.Equal(DiagnosticFormatter.Format(diagnostic, source, file) + "\n", Cartable("fmt", file).Error);
    }

    // A generated file can hold thousands of errors: the first 20 are shown, then how many are left. Errors that differ
    // count one each; the same error on 25 lines is one, with a note that lists the first others.
    [Fact]
    public void A_file_shows_its_first_20_errors_then_counts_the_others()
    {
        var file = Write("main.race", string.Concat(Enumerable.Range(0, 25).Select(i => $"private const X is 1 {i}\n")));
        var (code, _, error) = Cartable("fmt", file);
        Assert.Equal(ExitCode.Failure, code);
        Assert.Equal(20, error.Split("error[unexpected-token]").Length - 1);
        Assert.EndsWith($"5 more errors in {file} are not shown.\n", error);

        Write("main.race", string.Concat(Enumerable.Repeat("private const X is 1;\n", 25)));
        var same = Cartable("fmt", file).Error;
        Assert.Equal(1, same.Split("error[unexpected-character]").Length - 1);
        Assert.DoesNotContain("are not shown", same);
        Assert.Contains("= note: the same error on 24 other lines: 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, ...\n", same);
    }

    // So are the warnings of a file, which leave the run a success: 25 widths over the limit here, each on two lines. The
    // first 20 messages show 40 warnings, and the count of the others is in warnings, as in the summary, not in messages.
    [Fact]
    public void A_file_shows_its_first_20_warnings_then_counts_the_others()
    {
        Write(".editorconfig", "[*.race]\nmax_line_length = 20\n");
        var lines = Enumerable.Range(0, 50).Select(i => $"private const X is \"{new string('a', 10 + i / 2)}\"\n");
        var file = Write("main.race", string.Concat(lines));
        var (code, output, error) = Cartable("fmt", file);
        Assert.Equal(ExitCode.Success, code);
        Assert.Equal(20, error.Split("warning[line-too-long]").Length - 1);
        Assert.EndsWith($"10 more warnings in {file} are not shown.\n", error);
        Assert.Contains("50 warnings", output);
    }

    [Fact]
    public void Hidden_folders_are_skipped()
    {
        var generated = Write(Path.Combine(".cartable", "obj", "gen.race"), "broken(\n");
        var (code, output, _) = Cartable("fmt", Folder);
        Assert.Equal(ExitCode.Success, code);
        Assert.Contains("No .race file to format.", output);
        Assert.Equal("broken(\n", File.ReadAllText(generated));
    }

    [Theory]
    [InlineData("fmt", "--fix")]
    [InlineData("fmt", "no-such-folder")]
    public void Wrong_arguments_are_usage_errors(params string[] args)
    {
        var (code, _, error) = Cartable(args);
        Assert.Equal(ExitCode.Usage, code);
        Assert.Contains(DiagnosticCatalog.All.Where(entry => entry.Category.Slug == "command-line"), entry =>
            error.StartsWith($"error[{entry.Slug}]: ", StringComparison.Ordinal)
        );
        Assert.Contains("Run cartable fmt --help to see what it accepts.", error);
    }

    // A file named on the command line is read, and maybe rewritten, as Race: anything else is refused.
    [Fact]
    public void A_file_that_is_not_a_race_file_is_refused()
    {
        var notes = Write("notes.txt", "// not Race\n");
        var (code, _, error) = Cartable("fmt", notes);
        Assert.Equal(ExitCode.Usage, code);
        Assert.StartsWith($"error[invalid-path]: {notes}: not a `.race` file", error);
        Assert.Equal("// not Race\n", File.ReadAllText(notes));
    }

    // `été` in Latin-1 is not UTF-8: the file is refused and keeps its bytes, never rewritten with U+FFFD.
    [Fact]
    public void A_file_that_is_not_utf8_is_refused_and_keeps_its_bytes()
    {
        var file = Path.Combine(Folder, "latin1.race");
        byte[] bytes = [.. "private fn  main( )\n    print(\""u8, 0xE9, (byte)'t', 0xE9, .. "\")\n"u8];
        File.WriteAllBytes(file, bytes);
        var (code, output, error) = Cartable("fmt", file);
        Assert.Equal(ExitCode.Failure, code);
        Assert.Equal(
            $"error[file-not-utf8]: cannot format {file}: it is not UTF-8 text, the encoding of every Race source  "
                + $"{DiagnosticCatalog.FileNotUtf8.Code}\n",
            error
        );
        Assert.Contains("1 file could not be read or written", output);
        Assert.Equal(bytes, File.ReadAllBytes(file));
    }

    // A UTF-8 byte order mark is read like any UTF-8, and the formatted file is written without it.
    [Fact]
    public void A_utf8_file_with_a_byte_order_mark_is_formatted()
    {
        var file = Path.Combine(Folder, "bom.race");
        File.WriteAllBytes(file, [0xEF, 0xBB, 0xBF, .. "private fn  main( )\n    pass\n"u8]);
        var (code, _, _) = Cartable("fmt", file);
        Assert.Equal(ExitCode.Success, code);
        Assert.Equal("private fn main()\n    pass\n"u8.ToArray(), File.ReadAllBytes(file));
    }
}
