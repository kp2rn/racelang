using System.Globalization;
using System.Resources;

namespace Cartable.Syntax;

/// <summary>
/// An entry of the catalog of diagnostics (<see cref="DiagnosticCatalog"/>): a rule of Race that was broken, under a
/// name and a code. Several messages share an entry, one for each way of breaking the rule, habits of other languages
/// included; the messages are in <c>Resources/Messages.resx</c>, the explanation of the entry in
/// <c>Resources/Explanations.resx</c>.
/// </summary>
/// <param name="Category">The family of the entry: the first character of its code.</param>
/// <param name="Number">The last three digits, <c>1</c> to <c>999</c>, given in order in the category.</param>
/// <param name="Slug">
/// The name of the entry, such as <c>invalid-declaration</c>: what the output shows, <c>error[invalid-declaration]</c>,
/// and what links, <c>cartable explain</c> and settings rely on. Never translated.
/// </param>
/// <param name="Severity">The severity of the diagnostic by default.</param>
/// <param name="Wrong">Race code that gives the diagnostic, for its explanation; null when it has none.</param>
/// <param name="Right">The same code, fixed; null when it has none.</param>
public sealed record DiagnosticDescriptor(
    DiagnosticCategory Category,
    int Number,
    string Slug,
    DiagnosticSeverity Severity,
    string? Wrong = null,
    string? Right = null
)
{
    static readonly ResourceManager Explanations = new(
        "Cartable.Syntax.Resources.Explanations",
        typeof(DiagnosticDescriptor).Assembly
    );

    /// <summary>The character of the category, then the number in three digits: <c>3014</c>, <c>F001</c>.</summary>
    public string Code => Category.Code + Number.ToString("D3", CultureInfo.InvariantCulture);

    /// <summary>
    /// What happened, why it is a problem and how to fix it, in a language (<c>cartable explain</c>).
    /// </summary>
    /// <param name="culture">The language; the current UI language when null.</param>
    /// <returns>The explanation, in English when the language has no translation of it.</returns>
    /// <exception cref="InvalidOperationException">The entry has no explanation: a test of the catalog prevents it.</exception>
    public string Explain(CultureInfo? culture = null) => NameOf(Slug, culture);

    // The text of a key of Explanations.resx: a slug, or the name of a category (`category-syntax`).
    internal static string NameOf(string key, CultureInfo? culture) =>
        Languages.Pseudo(
            Explanations.GetString(key, culture ?? CultureInfo.CurrentUICulture)
                ?? throw new InvalidOperationException($"{key} has no text in Explanations.resx."),
            culture ?? CultureInfo.CurrentUICulture
        );
}
