using System.Globalization;
using Cartable.Cli.Files;
using Cartable.Cli.Localization;
using Cartable.Cli.Output;
using Cartable.Cli.Settings;
using Cartable.Syntax;

namespace Cartable.Cli.Commands.Fmt;

/// <summary>
/// The output of <c>cartable fmt</c>, in the current UI language: a line for each file it changed or would change, the
/// errors of each file that has some, the warnings of each file it wrote or found formatted, then one summary line with
/// the time it took.
/// </summary>
internal static class FmtReport
{
    // A generated file can hold thousands of errors or of long lines, which would bury the first ones; clang stops at 20
    // errors too.
    const int Shown = 20;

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
                WriteDiagnostics(terminal, file.Diagnostics, file.Text, file.Path, UiText.FmtMoreErrors);
                break;
            case FileOutcome.BadSettings:
                foreach (var problem in file.Settings ?? [])
                    WriteProblem(terminal, problem);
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
        if (file.OnDisk is { Findings.IsEmpty: false } onDisk)
            WriteDiagnostics(terminal, onDisk.Findings, onDisk.Text, file.Path, UiText.FmtMoreWarnings);
    }

    // Each message once, the same one on other lines being a note of the first; the first messages of a file, then how
    // many are left. Only the messages shown are laid out.
    static void WriteDiagnostics(Terminal terminal, IEnumerable<Diagnostic> diagnostics, string text, string path, UiText more)
    {
        var (layouts, count) = DiagnosticFormatter.Layout(diagnostics, text, path, CultureInfo.CurrentUICulture, Shown);
        foreach (var lines in layouts)
            DiagnosticView.Write(terminal.Error, lines);
        if (count > Shown)
            terminal.Error.WriteTemplate(more, Theme.Muted, ("count", count - Shown, Theme.Muted), ("path", path, Theme.Path));
    }

    // A problem of an .editorconfig at its line, as an error in a source; one that could not be read, on one line.
    static void WriteProblem(Terminal terminal, SettingsProblem problem)
    {
        var path = SourceFiles.Display(problem.Path);
        if (problem.Diagnostic is { } diagnostic)
            DiagnosticView.Write(
                terminal.Error,
                DiagnosticFormatter.Layout(diagnostic, problem.Text, path, CultureInfo.CurrentUICulture)
            );
        else if (problem.Failure is (var code, var reason))
            terminal.Error.WriteError(
                code,
                Theme.Template(
                    UiText.SettingsCannotRead,
                    Theme.Strong,
                    ("path", path, Theme.Path),
                    ("reason", Ui.Text(reason), Theme.Strong)
                )
            );
    }

    // `✓ 2 files formatted, 31 already formatted, 1 warning (0.18s)`, or `✗ 1 file with errors left unchanged, ...`. As
    // in the exit code, a warning fails the run with --check only.
    public static void WriteSummary(Terminal terminal, IReadOnlyList<FormattedFile> files, bool check, TimeSpan elapsed)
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
        var warnings = files.Sum(file => file.OnDisk?.Findings.Length ?? 0);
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
            warnings > 0 ? Ui.Text(UiText.SummaryWarnings, ("count", warnings)) : null,
        ];
        var seconds = elapsed.TotalSeconds.ToString("0.00", CultureInfo.CurrentCulture);
        var problem = bugs + failed + errors + settings + notFormatted > 0 || check && warnings > 0;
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
        // Once a run, the way to the explanation of the first error that teaches a rule, `unexpected-token` naming none,
        // or else of the first warning.
        var shownErrors = files.SelectMany(file =>
            file.Diagnostics.Concat((file.Settings ?? []).Select(problem => problem.Diagnostic).OfType<Diagnostic>())
        );
        var shownWarnings = files.SelectMany(file => file.OnDisk?.Findings ?? []);
        if (
            shownErrors
                .Concat(shownWarnings)
                .FirstOrDefault(diagnostic => diagnostic.Descriptor != DiagnosticCatalog.UnexpectedToken) is
            { } first
        )
            terminal.Out.WriteTemplate(
                UiText.HintExplain,
                Theme.Muted,
                ("command", $"cartable explain {first.Slug}", Theme.Command)
            );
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
