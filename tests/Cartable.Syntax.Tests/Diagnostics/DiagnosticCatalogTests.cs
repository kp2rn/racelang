using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Resources;
using System.Text.RegularExpressions;
using Cartable.Tests;
using Xunit;

namespace Cartable.Syntax.Tests;

/// <summary>The catalog of diagnostics holds together: codes, names, explanations, examples, tests.</summary>
public sealed partial class DiagnosticCatalogTests
{
    static readonly ResourceManager Explanations = new("Cartable.Syntax.Resources.Explanations", typeof(Diagnostic).Assembly);

    [Fact]
    public void Every_entry_is_listed_once_in_the_order_of_its_code()
    {
        var properties = typeof(DiagnosticCatalog)
            .GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(property => property.PropertyType == typeof(DiagnosticDescriptor))
            .Select(property => (DiagnosticDescriptor)property.GetValue(null)!);
        Assert.Equal(properties.OrderBy(entry => entry.Code), DiagnosticCatalog.All.OrderBy(entry => entry.Code));
        Assert.Equal(DiagnosticCatalog.All.OrderBy(entry => entry.Code, StringComparer.Ordinal), DiagnosticCatalog.All);
        Assert.Equal(DiagnosticCatalog.All.Length, DiagnosticCatalog.All.Select(entry => entry.Code).Distinct().Count());
        Assert.Equal(DiagnosticCatalog.All.Length, DiagnosticCatalog.All.Select(entry => entry.Slug).Distinct().Count());
    }

    // The digit of the category, then three decimal digits, never 000; one digit and one slug per category, listed in
    // the order of their digits; the category of each entry is listed; slugs are kebab-case.
    [Fact]
    public void Every_code_is_well_formed_and_in_a_listed_category()
    {
        Assert.All(DiagnosticCatalog.All, entry =>
        {
            Assert.Matches(Code(), entry.Code);
            Assert.Matches("^[a-z0-9]+(-[a-z0-9]+)*$", entry.Slug);
            Assert.Contains(entry.Category, DiagnosticCatalog.Categories);
        });
        var categories = DiagnosticCatalog.Categories;
        Assert.Equal(categories.OrderBy(category => category.Digit), categories);
        Assert.Equal(categories.Length, categories.Select(category => category.Digit).Distinct().Count());
        Assert.Equal(categories.Length, categories.Select(category => category.Slug).Distinct().Count());
    }

    public static TheoryData<string> Cultures() => new(Languages.Supported.Select(language => language.Name));

    // Each language has every key and no other: the name of every category, the explanation of every entry.
    [Theory]
    [MemberData(nameof(Cultures))]
    public void Every_language_names_every_category_and_explains_every_entry(string language)
    {
        var culture = language == "en" ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(language);
        var keys = Explanations
            .GetResourceSet(culture, createIfNotExists: true, tryParents: false)!
            .Cast<DictionaryEntry>()
            .Select(entry => (string)entry.Key)
            .Order();
        var expected = DiagnosticCatalog
            .Categories.Select(category => $"category-{category.Slug}")
            .Concat(DiagnosticCatalog.All.Select(entry => entry.Slug))
            .Order();
        Assert.Equal(expected, keys);
    }

    public static TheoryData<string> ExampleSlugs() =>
        new(
            DiagnosticCatalog
                .All.Where(entry => entry.Category.Slug == "syntax" && entry.Right is not null)
                .Select(entry => entry.Slug)
        );

    // The wrong example gives its code and no other, as the body of a function or else as a file, and the right one no
    // error there.
    [Theory]
    [MemberData(nameof(ExampleSlugs))]
    public void The_wrong_example_gives_its_code_and_the_right_one_none(string slug)
    {
        var entry = DiagnosticCatalog.Find(slug)!;
        Func<string, string>[] forms = [Body, code => code];
        var form = entry.Wrong is null
            ? forms.First(wrap => SyntaxTree.Parse(wrap(entry.Right!)).Diagnostics.IsEmpty)
            : forms.FirstOrDefault(wrap =>
                SyntaxTree.Parse(wrap(entry.Wrong)).Diagnostics is { IsEmpty: false } found
                && found.All(diagnostic => diagnostic.Descriptor == entry)
            );
        Assert.True(form is not null, $"{slug}: its wrong example does not give it alone");
        if (entry.Right is not null)
            Assert.Empty(SyntaxTree.Parse(form(entry.Right)).Diagnostics.Select(diagnostic => diagnostic.Code));
    }

    // A code that no test reaches could break unseen: its slug or its property must appear in the code of a test, out of
    // its comments, or in an expected output. just update-expected rewrites the expected outputs as the tests run: this
    // test does not read them then.
    [Fact]
    public void Every_code_is_reached_by_a_test()
    {
        Assert.SkipWhen(Expected.Updating, "just update-expected rewrites the expected outputs that this test reads.");
        var tests = Path.Combine(Expected.RepositoryRoot, "tests");
        var texts = Directory
            .EnumerateFiles(tests, "*.*", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".txt", StringComparison.Ordinal))
            .Where(path =>
                !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            )
            .Where(path => !path.EndsWith(nameof(DiagnosticCatalogTests) + ".cs", StringComparison.Ordinal))
            .Select(path =>
                path.EndsWith(".cs", StringComparison.Ordinal)
                    ? CommentOrText().Replace(File.ReadAllText(path), match => match.Value[0] == '"' ? match.Value : "")
                    : File.ReadAllText(path)
            )
            .ToList();
        var property = typeof(DiagnosticCatalog)
            .GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(info => info.PropertyType == typeof(DiagnosticDescriptor))
            .ToDictionary(info => (DiagnosticDescriptor)info.GetValue(null)!, info => info.Name);
        var unreached = DiagnosticCatalog
            .All.Where(entry =>
                !texts.Any(text =>
                    text.Contains($"[{entry.Slug}]", StringComparison.Ordinal)
                    || text.Contains($"\"{entry.Slug}\"", StringComparison.Ordinal)
                    || text.Contains($"DiagnosticCatalog.{property[entry]}", StringComparison.Ordinal)
                )
            )
            .Select(entry => entry.Slug);
        Assert.Empty(unreached);
    }

    // Each line indented by one level, as the body of `private fn main()`.
    static string Body(string code) => "private fn main()\n" + string.Concat(code.Split('\n').Select(line => $"    {line}\n"));

    [GeneratedRegex("^[1-9A-F](?!000)[0-9]{3}$")]
    private static partial Regex Code();

    // A text literal on one line, which keeps the `//` in it, a line comment, or a block comment.
    [GeneratedRegex(@"""(?:[^""\\\n]|\\.)*""|//[^\n]*|/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex CommentOrText();
}
