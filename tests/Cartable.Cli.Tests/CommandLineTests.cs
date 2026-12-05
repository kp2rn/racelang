using Cartable.Cli.Output;
using Cartable.Syntax;
using Xunit;

namespace Cartable.Cli.Tests;

public sealed class CommandLineTests : CartableRunner
{
    [Fact]
    public void Help_lists_the_commands_and_the_exit_codes()
    {
        var (code, output, _) = Cartable("--help");
        Assert.Equal(ExitCode.Success, code);
        Assert.StartsWith($"cartable {VersionView.Version} — The Race compiler", output);
        Assert.Contains("Commands:", output);
        Assert.Matches(@"\n  fmt +Formats \.race files", output);
        Assert.Contains("-h, --help", output);
        Assert.Contains("Exit codes:", output);
    }

    [Fact]
    public void A_command_has_its_own_help()
    {
        var (code, output, _) = Cartable("fmt", "--help");
        Assert.Equal(ExitCode.Success, code);
        Assert.Contains("cartable fmt [<paths>...] [options]", output);
        Assert.Contains("--check", output);
        Assert.Contains("-h, --help", output);
    }

    [Fact]
    public void Version_starts_with_the_version_of_the_build()
    {
        var (code, output, _) = Cartable("--version");
        Assert.Equal(ExitCode.Success, code);
        // The version of Directory.Build.props, 0.1.0-alpha.N, with the configuration and maybe the commit of the build.
        Assert.Matches(@"^cartable 0\.1\.0-alpha\.\d+ \(debug(, [0-9a-f]{7})?\)\n$", output);
    }

    [Fact]
    public void Cartable_alone_shows_the_help_as_a_usage_error()
    {
        var (code, output, error) = Cartable();
        Assert.Equal(ExitCode.Usage, code);
        Assert.Empty(output);
        Assert.Contains("Commands:", error);
    }

    [Fact]
    public void An_unknown_command_is_a_usage_error()
    {
        var (code, _, error) = Cartable("build");
        Assert.Equal(ExitCode.Usage, code);
        Assert.StartsWith(
            $"error[invalid-command-line]: 'build' is not a cartable command.  {DiagnosticCatalog.InvalidCommandLine.Code}\n",
            error
        );
        Assert.Contains("Run cartable --help to see what it accepts.", error);
    }
}
