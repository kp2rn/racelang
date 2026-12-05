using System.CommandLine;
using System.CommandLine.Help;
using System.CommandLine.Parsing;
using System.Globalization;
using Cartable.Cli.Commands.Explain;
using Cartable.Cli.Commands.Fmt;
using Cartable.Cli.Localization;
using Cartable.Cli.Output;
using Cartable.Syntax;

namespace Cartable.Cli;

/// <summary>
/// The <c>cartable</c> command: its command tree, the parsing of the command line, the language of the output, and
/// the exit code. P1 ships <c>cartable fmt</c>; <c>new</c>, <c>build</c>, <c>run</c>, <c>check</c>,
/// <c>test</c> and <c>clean</c> come with P4. Each command is a folder of <c>Commands/</c>, with the command line it
/// accepts and the code that runs it.
/// </summary>
internal static class CartableApp
{
    public const string IssuesUrl = "https://github.com/kp2rn/racelang/issues";

    const string LanguageOption = "--lang";

    /// <summary>
    /// Runs the command line in the language <c>--lang</c> asks for, or else <c>CARTABLE_LANG</c>, or else the
    /// system's. The language is set before the command line is parsed, so that System.CommandLine writes its own
    /// errors in it too, and given back after.
    /// </summary>
    /// <param name="args">The arguments of the command line.</param>
    /// <param name="terminal">Where the output goes.</param>
    /// <param name="environmentLanguage">
    /// The value of <c>CARTABLE_LANG</c>; one Cartable does not speak is ignored.
    /// </param>
    public static int Run(string[] args, Terminal terminal, string? environmentLanguage = null)
    {
        var (ui, format) = (CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture);
        var (requested, rest) = RequestedLanguage(args);
        var language = requested ?? Spoken(environmentLanguage);
        if (language is not null)
            (CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture) = (language, language);
        try
        {
            return Run(rest, terminal, alone: rest.Length == 0);
        }
        // Any exception is a bug in cartable, wherever it comes from: building the command tree, parsing or running.
        catch (Exception exception)
        {
            terminal.Error.WriteError(DiagnosticCatalog.InternalError, Ui.Text(UiText.InternalError));
            terminal.Error.WriteParts((Ui.Text(UiText.InternalErrorReport, ("url", IssuesUrl)), Theme.Plain));
            terminal.Error.WriteParts(($"{exception.GetType().Name}: {exception.Message}", Theme.Muted));
            return ExitCode.InternalError;
        }
        finally
        {
            (CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture) = (ui, format);
        }
    }

    static int Run(string[] args, Terminal terminal, bool alone)
    {
        var names = Languages.Supported.Select(language => language.Name).ToList();
        var lang = new Option<string>(LanguageOption)
        {
            Description = Ui.Text(UiText.LangOption),
            HelpName = string.Join("|", names),
            Recursive = true,
        };
        lang.Validators.Add(result =>
        {
            if (result.GetValueOrDefault<string>() is { } value && Spoken(value) is null)
                AddError(
                    result,
                    DiagnosticCatalog.InvalidCommandLine,
                    Ui.Text(UiText.UnknownLanguage, ("language", value), ("languages", string.Join(", ", names)))
                );
        });

        var root = new RootCommand(Ui.Text(UiText.AppDescription)) { Options = { lang } };
        root.Subcommands.Add(FmtCommand.Create(terminal));
        root.Subcommands.Add(ExplainCommand.Create(terminal));
        foreach (var option in root.Options)
        {
            if (option is HelpOption help)
                (help.Description, help.Action) = (Ui.Text(UiText.HelpOption), new HelpView(terminal));
            else if (option is VersionOption version)
                (version.Description, version.Action) = (Ui.Text(UiText.VersionOption), new VersionView(terminal));
        }

        var result = root.Parse(args);
        if (result.Errors.Count > 0)
            return UsageError(result, terminal, alone);
        return result.Invoke(new InvocationConfiguration { EnableDefaultExceptionHandler = false });
    }

    // `cartable` alone, or with only its language, shows the commands; any other mistake is shown with where to find
    // the right form.
    static int UsageError(ParseResult result, Terminal terminal, bool alone)
    {
        var command = result.CommandResult.Command;
        if (alone)
        {
            HelpView.Write(terminal.Error, command);
            return ExitCode.Usage;
        }
        // `cartable build`: one clear message, rather than "no command" and "unrecognized argument".
        // `cartable --lang de`: the error of the language, without the missing command that follows from it.
        var specific = result.Errors.Where(error => error.SymbolResult is not CommandResult { Command: RootCommand }).ToList();
        var errors =
            command is RootCommand && result.UnmatchedTokens is [var word, ..]
                ? [(DiagnosticCatalog.InvalidCommandLine, Ui.Text(UiText.UnknownCommand, ("word", word)))]
                : (specific.Count > 0 ? specific : result.Errors).Select(error => Coded(error.Message));
        foreach (var (code, message) in errors)
            terminal.Error.WriteError(code, message);
        var help = command is RootCommand ? "cartable --help" : $"cartable {command.Name} --help";
        terminal.Error.WriteTemplate(UiText.UsageHint, Theme.Muted, ("command", help, Theme.Command));
        return ExitCode.Usage;
    }

    /// <summary>
    /// Reports a wrong command line with its diagnostic. System.CommandLine keeps only the text of an error, so the
    /// slug travels in front of it, then <see cref="UsageError"/> takes it back.
    /// </summary>
    internal static void AddError(SymbolResult result, DiagnosticDescriptor code, string message) =>
        result.AddError($"{code.Slug} {message}");

    // An error of AddError, with its diagnostic; any other is an error of System.CommandLine itself.
    static (DiagnosticDescriptor Code, string Message) Coded(string error) =>
        error.IndexOf(' ', StringComparison.Ordinal) is > 0 and var space
        && DiagnosticCatalog.All.FirstOrDefault(entry => entry.Slug == error[..space]) is { } code
            ? (code, error[(space + 1)..])
            : (DiagnosticCatalog.InvalidCommandLine, error);

    // The language of `--lang fr` or `--lang=fr`, read before the command line is parsed, and the other arguments: the
    // option has done its work, so `cartable --lang fr --version` parses as `cartable --version`. A language Cartable
    // does not speak stays in the arguments, for the parser to report.
    static (CultureInfo? Language, string[] Others) RequestedLanguage(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            var (value, count) =
                args[i] == LanguageOption && i + 1 < args.Length ? (args[i + 1], 2)
                : args[i].StartsWith(LanguageOption + "=", StringComparison.Ordinal)
                    ? (args[i][(LanguageOption.Length + 1)..], 1)
                : (null, 0);
            if (value is null)
                continue;
            return Spoken(value) is { } language ? (language, [.. args[..i], .. args[(i + count)..]]) : (null, args);
        }
        return (null, args);
    }

    // A BCP 47 tag whose language Cartable speaks, itself or through its parents: `fr`, `fr-CA`, `FR`. The culture
    // keeps its region, for the formats of numbers; its texts are those of the language it falls back to.
    static CultureInfo? Spoken(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;
        try
        {
            var culture = CultureInfo.GetCultureInfo(name);
            return Languages.SupportedFor(culture) is null ? null : culture;
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }
}
