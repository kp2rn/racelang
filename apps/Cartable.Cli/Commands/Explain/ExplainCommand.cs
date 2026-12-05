using System.CommandLine;
using Cartable.Cli.Localization;
using Cartable.Cli.Output;
using Cartable.Syntax;
using Spectre.Console;

namespace Cartable.Cli.Commands.Explain;

/// <summary>
/// <c>cartable explain &lt;diagnostic&gt;</c>: what a diagnostic means, why it is a problem and how to fix it, with an
/// example. It takes a name, <c>invalid-declaration</c>, or a code, <c>3015</c>, in any case.
/// </summary>
internal static class ExplainCommand
{
    public static Command Create(Terminal terminal)
    {
        var code = new Argument<string>("diagnostic")
        {
            Description = Ui.Text(UiText.ExplainCodeArgument),
            HelpName = Ui.Text(UiText.ExplainCodeName),
        };
        code.Validators.Add(result =>
        {
            if (result.GetValueOrDefault<string>() is { } value && DiagnosticCatalog.Find(value) is null)
                CartableApp.AddError(
                    result,
                    DiagnosticCatalog.InvalidCommandLine,
                    Ui.Text(UiText.UnknownDiagnostic, ("code", value))
                );
        });

        var command = new Command("explain", Ui.Text(UiText.ExplainDescription));
        command.Arguments.Add(code);
        // The validator above refused any code that the catalog does not have.
        command.SetAction(result => Run(terminal, DiagnosticCatalog.Find(result.GetValue(code)!)!));
        return command;
    }

    static int Run(Terminal terminal, DiagnosticDescriptor entry)
    {
        var console = terminal.Out;
        // A key, not a word: each language names the severity in its own words.
        var severity = new MessageKey(entry.Severity == DiagnosticSeverity.Error ? "error" : "warning");
        console.WriteParts((entry.Slug, Theme.Command), (Theme.CodeSeparator + entry.Code, Theme.Muted));
        console.WriteParts((Ui.Text(UiText.ExplainSeverity, ("severity", severity)), Theme.Muted));
        console.WriteLine();
        console.WriteParts((entry.Explain(), Theme.Plain));
        WriteExample(console, UiText.ExplainWrong, entry.Wrong);
        WriteExample(console, UiText.ExplainRight, entry.Right);
        return ExitCode.Success;
    }

    // `Wrong:` or `Right:`, then the code, indented, from left to right in every language.
    static void WriteExample(IAnsiConsole console, UiText title, string? code)
    {
        if (code is null)
            return;
        console.WriteLine();
        console.WriteParts((Ui.Text(title), Theme.Strong));
        foreach (var line in code.Split('\n'))
            console.WriteCode(("    " + line, Theme.Plain));
    }
}
