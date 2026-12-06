using Cartable.Cli.Localization;
using Cartable.Syntax;

namespace Cartable.Cli.Settings;

/// <summary>
/// Why Cartable cannot apply an <c>.editorconfig</c> to the <c>.race</c> files it governs, which stay unformatted while it
/// stands (docs/cli.md): an <c>invalid-editorconfig</c> at a place of its text, or why it could not be read.
/// </summary>
/// <param name="Path">The full path of the <c>.editorconfig</c>.</param>
/// <param name="Text">Its text, where <paramref name="Diagnostic"/> is; empty when it could not be read.</param>
/// <param name="Diagnostic">What is wrong in the text; null when the file could not be read.</param>
/// <param name="Failure">Why the file could not be read: <c>file-access</c> or <c>file-not-utf8</c>, and the reason.</param>
internal sealed record SettingsProblem(
    string Path,
    string Text,
    Diagnostic? Diagnostic,
    (DiagnosticDescriptor Code, UiText Reason)? Failure = null
);
