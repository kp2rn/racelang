using System.Collections.Immutable;
using Cartable.Cli.Settings;
using Cartable.Syntax;

namespace Cartable.Cli.Commands.Fmt;

/// <summary>
/// A file that <c>cartable fmt</c> read: its path as shown, its text, what was done, its errors, and, when it could not
/// be read, written or formatted, why; for a bug in cartable, the exception too, as <c>Type: message</c>; for an
/// <c>.editorconfig</c> that cannot apply, the problems that no file before it showed.
/// </summary>
internal sealed record FormattedFile(
    string Path,
    string Text,
    FileOutcome Outcome,
    ImmutableArray<Diagnostic> Diagnostics,
    (DiagnosticDescriptor Code, string Reason)? Failure = null,
    string? Bug = null,
    IReadOnlyList<SettingsProblem>? Settings = null
);
