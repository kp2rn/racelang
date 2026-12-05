using System.Text;
using Cartable.Cli.Commands.Fmt;
using Cartable.Cli.Output;
using Cartable.Syntax;
using Xunit;

namespace Cartable.Cli.Tests;

/// <summary>
/// The exit codes that the other tests do not reach: a bug in cartable, and a file that cannot be read.
/// </summary>
public sealed class ExitCodeTests : CartableRunner
{
    // Any exception while a command runs is a bug: cartable says so, asks for a report, and exits with 101.
    [Fact]
    public void A_bug_in_cartable_exits_with_101_and_asks_for_a_report()
    {
        var file = Write("main.race", "private fn main()\n    pass\n");
        var error = new StringWriter();
        var code = CartableApp.Run(["fmt", file], Terminal.ForWriters(new BrokenWriter(), error));
        Assert.Equal(ExitCode.InternalError, code);
        Assert.Contains("error[internal-error]: cartable stopped on an internal error", error.ToString());
        Assert.Contains(CartableApp.IssuesUrl, error.ToString());
        Assert.Contains("InvalidOperationException: the output is broken", error.ToString());
    }

    // A bug of the formatter on one file, such as a text that does not read as its source: that file is reported and
    // never written, and --check does not call it formatted, nor one to format; the next files are formatted, and
    // cartable exits with 101 at the end. A formatter that fails stands for the bug, since none is known.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_bug_on_one_file_is_reported_there_and_the_next_files_are_formatted(bool check)
    {
        string[] files = [.. "abc".Select(name => Write($"{name}.race", $"private fn  {name}()\n    pass\n"))];
        var (output, error) = (new StringWriter(), new StringWriter());
        var code = FmtCommand.Run(Terminal.ForWriters(output, error), [Folder], check, (tree, options) =>
            tree.Text.Contains("b()", StringComparison.Ordinal)
                ? throw new InvalidOperationException("a bug")
                : Formatter.Format(tree, options)
        );
        Assert.Equal(ExitCode.InternalError, code);
        Assert.Contains($"error[internal-error]: cannot format {files[1]}: internal error", error.ToString());
        Assert.Contains($"This is a bug in cartable: please report it at {CartableApp.IssuesUrl}.", error.ToString());
        Assert.Contains("InvalidOperationException: a bug", error.ToString());
        Assert.Contains(
            $"1 file stopped by a bug in cartable, 2 files {(check ? "not formatted" : "formatted")}",
            output.ToString()
        );
        string[] expected = check
            ? ["private fn  a()\n    pass\n", "private fn  b()\n    pass\n", "private fn  c()\n    pass\n"]
            : ["private fn a()\n    pass\n", "private fn  b()\n    pass\n", "private fn c()\n    pass\n"];
        Assert.Equal(expected, files.Select(File.ReadAllText));
    }

    // Another process holds the file: cartable fmt reports it, changes nothing, and exits with 1.
    [Fact]
    public void A_file_that_cannot_be_read_is_reported_and_left_alone()
    {
        const string source = "private fn  main( )\n    pass\n";
        var file = Write("main.race", source);
        using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var (code, output, error) = Cartable("fmt", file);
            Assert.Equal(ExitCode.Failure, code);
            Assert.StartsWith($"error[file-access]: cannot format {file}: ", error);
            Assert.Contains("1 file could not be read or written", output);
        }
        Assert.Equal(source, File.ReadAllText(file));
    }

    sealed class BrokenWriter : TextWriter
    {
        public override Encoding Encoding => Encoding.UTF8;

        public override void Write(char value) => throw new InvalidOperationException("the output is broken");
    }
}
