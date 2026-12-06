using System.CommandLine;
using System.Diagnostics;
using System.Text;
using Cartable.Cli.Files;
using Cartable.Cli.Localization;
using Cartable.Cli.Output;
using Cartable.Cli.Settings;
using Cartable.Syntax;

namespace Cartable.Cli.Commands.Fmt;

/// <summary>
/// <c>cartable fmt [--check] [paths...]</c>: rewrites <c>.race</c> files in the canonical form of spec 3.5, with the
/// options of their <c>.editorconfig</c>, in place, and warns of what goes over its limits. A file with errors is not
/// formatted: its errors are shown. With <c>--check</c>, nothing changes and the command fails when a file is not in
/// canonical form or has a warning, as in CI.
/// </summary>
internal static class FmtCommand
{
    public static Command Create(Terminal terminal)
    {
        var check = new Option<bool>("--check") { Description = Ui.Text(UiText.FmtCheckOption) };
        var paths = new Argument<string[]>("paths")
        {
            Description = Ui.Text(UiText.FmtPathsArgument),
            HelpName = Ui.Text(UiText.FmtPathsName),
            Arity = ArgumentArity.ZeroOrMore,
        };
        paths.Validators.Add(SourceFiles.Validate);

        var command = new Command("fmt", Ui.Text(UiText.FmtDescription));
        command.Options.Add(check);
        command.Arguments.Add(paths);
        command.SetAction(result =>
            Run(terminal, result.GetValue(paths) is { Length: > 0 } given ? given : ["."], result.GetValue(check))
        );
        return command;
    }

    // `format` is Formatter.Format, which a test replaces by a formatter that fails.
    internal static int Run(
        Terminal terminal,
        string[] paths,
        bool check,
        Func<SyntaxTree, FormatOptions, FormattedText?>? format = null
    )
    {
        var clock = Stopwatch.StartNew();
        var settings = new EditorConfig();
        var shown = new HashSet<(string Path, int At)>();
        var files = new List<FormattedFile>();
        foreach (var path in SourceFiles.Find(paths, settings.Listed))
        {
            var file = Format(path, check, settings, format ?? Formatter.Format);
            // A problem of an .editorconfig shows once, with the first file that it leaves unchanged: a place of a file
            // has one problem.
            if (file.Settings is { } problems)
                file = file with
                {
                    Settings = [.. problems.Where(problem => shown.Add((problem.Path, problem.Diagnostic?.Span.Start ?? -1)))],
                };
            FmtReport.WriteFile(terminal, file);
            files.Add(file);
        }
        FmtReport.WriteSummary(terminal, files, check, clock.Elapsed);
        // A warning fails a check only: cartable fmt did all it could with the file.
        return files.Any(file => file.Outcome == FileOutcome.InternalError) ? ExitCode.InternalError
            : files.Any(file =>
                file.Outcome is not (FileOutcome.Unchanged or FileOutcome.Formatted)
                || check && file.OnDisk is { Findings.IsEmpty: false }
            )
                ? ExitCode.Failure
            : ExitCode.Success;
    }

    static FormattedFile Format(
        string path,
        bool check,
        EditorConfig settings,
        Func<SyntaxTree, FormatOptions, FormattedText?> format
    )
    {
        var shown = SourceFiles.Display(path);
        try
        {
            // While an .editorconfig of the file cannot apply, the file is left as it is: the editor would undo the format.
            var (options, problems) = settings.For(path);
            if (problems.Count > 0)
                return new FormattedFile(shown, "", FileOutcome.BadSettings, [], Settings: problems);
            var text = TextFiles.ReadUtf8(path);
            var tree = SyntaxTree.Parse(text);
            // Formatter.Format checks its text: one that does not read as the source is a bug, an exception caught below.
            var formatted = format(tree, options);
            var outcome =
                formatted is null ? FileOutcome.HasErrors
                : formatted.Text == text ? FileOutcome.Unchanged
                : check ? FileOutcome.NotFormatted
                : FileOutcome.Formatted;
            // Formatted means that the formatter gave a text, so `formatted` is not null.
            if (outcome == FileOutcome.Formatted)
                Replace(path, formatted!.Text);
            // The findings are shown with the text on disk, where their places are: none for a file left not formatted.
            var onDisk = outcome is FileOutcome.Unchanged or FileOutcome.Formatted ? formatted : null;
            return new FormattedFile(shown, text, outcome, tree.Diagnostics, OnDisk: onDisk);
        }
        catch (DecoderFallbackException)
        {
            return new FormattedFile(
                shown,
                "",
                FileOutcome.Failed,
                [],
                (DiagnosticCatalog.FileNotUtf8, Ui.Text(UiText.FmtNotUtf8))
            );
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new FormattedFile(
                shown,
                "",
                FileOutcome.Failed,
                [],
                (DiagnosticCatalog.FileAccess, Ui.Text(TextFiles.Reason(exception)))
            );
        }
        // Any other exception is a bug in cartable: the file is left as it is and reported, and the next ones are formatted.
        catch (Exception exception)
        {
            return new FormattedFile(
                shown,
                "",
                FileOutcome.InternalError,
                [],
                (DiagnosticCatalog.InternalError, Ui.Text(UiText.FmtInternalError)),
                $"{exception.GetType().Name}: {exception.Message}"
            );
        }
    }

    // The new text goes to a file beside the old one, which then replaces it in one step: a crash or a full disk
    // never leaves a half-written source. A symbolic link is formatted through, so the link stays a link; the
    // temporary name is random, so no file of the user is overwritten; the permissions of the file are kept.
    static void Replace(string path, string text)
    {
        var target = File.ResolveLinkTarget(path, returnFinalTarget: true)?.FullName ?? path;
        var temporary = $"{target}.{Path.GetRandomFileName()}.tmp";
        try
        {
            File.WriteAllText(temporary, text);
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(temporary, File.GetUnixFileMode(target));
            File.Move(temporary, target, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
