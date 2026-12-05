using System.Globalization;
using System.Text;
using Cartable.Tests;
using Xunit;

namespace Cartable.Syntax.Tests;

/// <summary>
/// Writes the reference of the diagnostics, docs/diagnostics.md, from the catalog and its English explanations,
/// and checks that the document of the repository is up to date: change the catalog, then run
/// <c>just update-expected</c>. <c>cartable explain</c> shows the same explanations in every language.
/// </summary>
public sealed class DiagnosticReferenceTests
{
    const int Width = 120;

    // The words of the document; the rest comes from the catalog and Explanations.resx.
    static readonly Labels Words = new(
        "Diagnostics",
        "Every error and warning of Cartable is an entry of this page: a rule of Race, with a name such as "
            + "`invalid-declaration`, which the output shows, `error[invalid-declaration]`, and a code such as `3015`: "
            + "the digit of its category, then a number. `cartable explain` takes either and shows the explanation in "
            + "your language; links to this page use the name. A category without entries keeps its digit for the work "
            + "that will fill it.",
        ["Category", "Name", "Entries"],
        "Code",
        "Severity",
        "error",
        "warning",
        "Wrong:",
        "Right:"
    );

    [Fact]
    public void The_reference_of_the_diagnostics_is_up_to_date() =>
        Expected.Match(Path.Combine("docs", "diagnostics.md"), Write(CultureInfo.GetCultureInfo("en"), Words));

    static string Write(CultureInfo culture, Labels words)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"# {words.Title}\n\n");
        text.Append(
            "<!-- Written by tests/Cartable.Syntax.Tests/Diagnostics/DiagnosticReferenceTests.cs from DiagnosticCatalog and "
                + "Resources/Explanations.resx: change those, then run `just update-expected`. -->\n\n"
        );
        Paragraph(text, words.Introduction);
        text.Append(CultureInfo.InvariantCulture, $"| {string.Join(" | ", words.Columns)} |\n");
        text.Append(CultureInfo.InvariantCulture, $"|{string.Concat(words.Columns.Select(_ => "---|"))}\n");
        foreach (var category in DiagnosticCatalog.Categories)
        {
            var count = DiagnosticCatalog.All.Count(entry => entry.Category == category);
            text.Append(CultureInfo.InvariantCulture, $"| `{category.Code}` | {category.Name(culture)} | {count} |\n");
        }

        // The entries are in the order of their codes, so their categories are too.
        foreach (var category in DiagnosticCatalog.All.GroupBy(entry => entry.Category))
        {
            text.Append(CultureInfo.InvariantCulture, $"\n## {category.Key.Code} {category.Key.Name(culture)}\n");
            foreach (var entry in category)
                WriteEntry(text, entry, culture, words);
        }
        return text.ToString();
    }

    static void WriteEntry(StringBuilder text, DiagnosticDescriptor entry, CultureInfo culture, Labels words)
    {
        var severity = entry.Severity == DiagnosticSeverity.Error ? words.Error : words.Warning;
        // The heading is the slug alone, so that links to it never depend on the code.
        text.Append(CultureInfo.InvariantCulture, $"\n### `{entry.Slug}`\n\n");
        text.Append(CultureInfo.InvariantCulture, $"{words.CodeTitle}: `{entry.Code}`. {words.SeverityTitle}: {severity}.\n\n");
        Paragraph(text, entry.Explain(culture));
        var language = entry.Category.Slug == "command-line" ? "sh" : "race";
        foreach (var (title, code) in new[] { (words.Wrong, entry.Wrong), (words.Right, entry.Right) })
            if (code is not null)
                text.Append(CultureInfo.InvariantCulture, $"{title}\n\n```{language}\n{code}\n```\n\n");
        text.Length--; // one blank line between entries, from the next heading
    }

    // A paragraph wrapped at the width of the documents, then a blank line.
    static void Paragraph(StringBuilder text, string paragraph)
    {
        var line = new StringBuilder();
        foreach (var word in paragraph.Split(' '))
        {
            if (line.Length > 0 && line.Length + 1 + word.Length > Width)
            {
                text.Append(line).Append('\n');
                line.Clear();
            }
            line.Append(line.Length > 0 ? " " : "").Append(word);
        }
        text.Append(line).Append("\n\n");
    }

    sealed record Labels(
        string Title,
        string Introduction,
        string[] Columns,
        string CodeTitle,
        string SeverityTitle,
        string Error,
        string Warning,
        string Wrong,
        string Right
    );
}
