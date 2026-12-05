using System.Globalization;

namespace Cartable.Syntax;

/// <summary>
/// A category of the catalog of diagnostics, its family: the first character of a code, <c>3</c> in <c>3014</c>. A
/// category may have no entries yet: its digit is kept for the work that fills it.
/// </summary>
/// <param name="Digit">
/// <c>0x1</c> to <c>0xF</c>, set once in <see cref="DiagnosticCatalog"/>, and frozen from the first release on, as the
/// codes that start with it are.
/// </param>
/// <param name="Slug">The name of the category in its resource keys, such as <c>syntax</c>; never shown.</param>
public sealed record DiagnosticCategory(int Digit, string Slug)
{
    /// <summary>The digit as the codes show it: <c>3</c>, or <c>A</c> to <c>F</c>.</summary>
    public string Code => Digit.ToString("X", CultureInfo.InvariantCulture);

    /// <summary>The name of the category in a language, such as "Syntax".</summary>
    /// <param name="culture">The language; the current UI language when null.</param>
    /// <exception cref="InvalidOperationException">The category has no name: a test of the catalog prevents it.</exception>
    public string Name(CultureInfo? culture = null) => DiagnosticDescriptor.NameOf($"category-{Slug}", culture);
}
