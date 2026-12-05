using Cartable.Cli.Localization;

namespace Cartable.Cli.Settings;

/// <summary>
/// Why Cartable cannot apply an <c>.editorconfig</c> to the <c>.race</c> files it governs, which stay unformatted while it
/// stands (docs/cli.md).
/// </summary>
/// <param name="Path">The full path of the <c>.editorconfig</c>.</param>
/// <param name="Line">The line, from 1; 0 for the whole file.</param>
/// <param name="Kind">What is wrong.</param>
/// <param name="Key">The key of the pair, lowercased, for a value.</param>
/// <param name="Value">The value of the pair, as written, for a value.</param>
/// <param name="Reason">Why the file could not be read.</param>
internal sealed record SettingsProblem(
    string Path,
    int Line,
    SettingsProblemKind Kind,
    string Key = "",
    string Value = "",
    UiText? Reason = null
);
