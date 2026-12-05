using System.Globalization;
using Cartable.Cli.Files;
using Cartable.Cli.Localization;
using Cartable.Cli.Output;
using Cartable.Cli.Settings;
using Cartable.Syntax;
using Spectre.Console;

namespace Cartable.Cli.Commands.Fmt;

/// <summary>
/// The output of <c>cartable fmt</c>, in the current UI language: a line for each file it changed or would change, the
/// errors of each file that has some, then one summary line with the time it took.
/// </summary>
internal static class FmtReport
{
    // A generated file can hold thousands of errors, which would bury the first ones; clang stops at 20 too.
    const int ShownErrors = 20;

    public static void WriteFile(Terminal terminal, FormattedFile file)
    {
        switch (file.Outcome)
        {
            case FileOutcome.Formatted:
                terminal.Out.WriteParts((Label(UiText.FmtFormatted), Theme.Success), (file.Path, Theme.Path));
                break;
            case FileOutcome.NotFormatted:
                terminal.Out.WriteParts((Label(UiText.FmtNotFormatted), Theme.Attention), (file.Path, Theme.Path));
                break;
            case FileOutcome.HasErrors:
                // Each message once: the same one on other lines is a note of the first. Only the messages shown are
                // laid out.
                var (errors, count) = DiagnosticFormatter.Layout(
                    file.Diagnostics,
                    file.Text,
                    file.Path,
                    CultureInfo.CurrentUICulture,
                    ShownErrors
                );
                foreach (var lines in errors)
                    DiagnosticView.Write(terminal.Error, lines);
                if (count > ShownErrors)
                    terminal.Error.WriteTemplate(
                        UiText.FmtMoreErrors,
                        Theme.Muted,
                        ("count", count - ShownErrors, Theme.Muted),
                        ("path", file.Path, Theme.Path)
                    );
                break;
            // shortcut: shown without a name and a code until the catalog of diagnostics has entries for them.
            case FileOutcome.BadSettings:
                foreach (var problem in file.Settings ?? [])
                    terminal.Error.WriteParts([.. Settings(problem)]);
                break;
            case FileOutcome.Failed or FileOutcome.InternalError when file.Failure is (var code, var reason):
                terminal.Error.WriteError(
                    code,
                    Theme.Template(
                        UiText.FmtCannotFormat,
                        Theme.Strong,
                        ("path", file.Path, Theme.Path),
                        ("reason", reason, Theme.Strong)
                    )
                );
                if (file.Bug is { } bug)
                {
                    terminal.Error.WriteParts(
                        (Ui.Text(UiText.InternalErrorReport, ("url", CartableApp.IssuesUrl)), Theme.Plain)
                    );
                    terminal.Error.WriteParts((bug, Theme.Muted));
                }
                break;
        }
    }

    // `✓ Formatted 2 files, 31 already formatted (0.18s)`, or `✗ 1 file with errors left unchanged, ...`.
    public static void WriteSummary(Terminal terminal, IReadOnlyList<FormattedFile> files, TimeSpan elapsed)
    {
        var (success, failure) = Theme.Marks(terminal.Out);
        if (files.Count == 0)
        {
            terminal.Out.WriteParts((success + " ", Theme.Success), (Ui.Text(UiText.FmtNoFile), Theme.Plain));
            return;
        }
        int Count(FileOutcome outcome) => files.Count(file => file.Outcome == outcome);
        var (bugs, failed, errors, settings, notFormatted, formatted, unchanged) = (
            Count(FileOutcome.InternalError),
            Count(FileOutcome.Failed),
            Count(FileOutcome.HasErrors),
            Count(FileOutcome.BadSettings),
            Count(FileOutcome.NotFormatted),
            Count(FileOutcome.Formatted),
            Count(FileOutcome.Unchanged)
        );
        string?[] parts =
        [
            bugs > 0 ? Ui.Text(UiText.SummaryInternalErrors, ("count", bugs)) : null,
            failed > 0 ? Ui.Text(UiText.SummaryFailed, ("count", failed)) : null,
            errors > 0 ? Ui.Text(UiText.SummaryErrors, ("count", errors)) : null,
            settings > 0 ? Ui.Text(UiText.SummarySettings, ("count", settings)) : null,
            notFormatted > 0 ? Ui.Text(UiText.SummaryNotFormatted, ("count", notFormatted)) : null,
            formatted > 0 ? Ui.Text(UiText.SummaryFormatted, ("count", formatted)) : null,
            unchanged == files.Count ? Ui.Text(UiText.SummaryUnchangedAlone, ("count", unchanged))
            : unchanged > 0 ? Ui.Text(UiText.SummaryUnchanged, ("count", unchanged))
            : null,
        ];
        var seconds = elapsed.TotalSeconds.ToString("0.00", CultureInfo.CurrentCulture);
        var problem = bugs + failed + errors + settings + notFormatted > 0;
        terminal.Out.WriteTemplate(
            UiText.SummaryLine,
            Theme.Plain,
            ("mark", problem ? failure : success, problem ? Theme.Error : Theme.Success),
            ("summary", string.Join(Ui.Text(UiText.ListSeparator), parts.OfType<string>()), Theme.Strong),
            ("elapsed", Ui.Text(UiText.SummaryElapsed, ("seconds", seconds)), Theme.Muted)
        );
        if (notFormatted > 0)
            terminal.Out.WriteTemplate(
                UiText.HintFormat,
                Theme.Muted,
                ("command", "cartable fmt", Theme.Command),
                ("count", notFormatted, Theme.Muted)
            );
        // Once a run, the way to the explanation of the first error that teaches a rule: `unexpected-token` names none.
        if (
            files
                .SelectMany(file => file.Diagnostics)
                .FirstOrDefault(diagnostic => diagnostic.Descriptor != DiagnosticCatalog.UnexpectedToken) is
            { } first
        )
            terminal.Out.WriteTemplate(
                UiText.HintExplain,
                Theme.Muted,
                ("command", $"cartable explain {first.Slug}", Theme.Command)
            );
    }

    // `.editorconfig:3: ...`, with the number of the line as a text: a number would get the separators of thousands of
    // the language.
    static List<(string Text, Style Style)> Settings(SettingsProblem problem)
    {
        var path = SourceFiles.Display(problem.Path);
        var line = problem.Line.ToString(CultureInfo.InvariantCulture);
        return problem.Kind switch
        {
            SettingsProblemKind.Unreadable => Theme.Template(
                UiText.SettingsCannotRead,
                Theme.Strong,
                ("path", path, Theme.Path),
                ("reason", Ui.Text(problem.Reason ?? UiText.FmtIoError), Theme.Strong)
            ),
            SettingsProblemKind.InvalidLine => Theme.Template(
                UiText.SettingsInvalidLine,
                Theme.Strong,
                ("path", path, Theme.Path),
                ("line", line, Theme.Path)
            ),
            SettingsProblemKind.TooLarge or SettingsProblemKind.UnknownKey => Theme.Template(
                problem.Kind == SettingsProblemKind.TooLarge ? UiText.SettingsTooLarge : UiText.SettingsUnknownKey,
                Theme.Strong,
                ("path", path, Theme.Path),
                ("line", line, Theme.Path),
                ("name", problem.Key, Theme.Command),
                ("value", problem.Value, Theme.Command)
            ),
            _ => Theme.Template(
                UiText.SettingsValue,
                Theme.Strong,
                ("path", path, Theme.Path),
                ("line", line, Theme.Path),
                // The key chooses the branch of the template that explains it, and shows as a name.
                ("key", new MessageKey(problem.Key), Theme.Command),
                ("name", problem.Key, Theme.Command),
                ("value", problem.Value, Theme.Command)
            ),
        };
    }

    // `  formatted      path`: the labels of the language padded to the widest on screen, so that the paths line up.
    static string Label(UiText label)
    {
        var (formatted, notFormatted) = (Ui.Text(UiText.FmtFormatted), Ui.Text(UiText.FmtNotFormatted));
        var width = Math.Max(DisplayWidth.Of(formatted), DisplayWidth.Of(notFormatted)) + 2;
        var text = Ui.Text(label);
        return "  " + text + new string(' ', width - DisplayWidth.Of(text));
    }
}
