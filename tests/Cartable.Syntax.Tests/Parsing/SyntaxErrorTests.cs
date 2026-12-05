using System.Globalization;
using Cartable.Tests;
using Xunit;

namespace Cartable.Syntax.Tests;

/// <summary>
/// The teaching syntax errors: each file of tests/errors holds one kind of mistake, and the .txt beside it what the
/// user sees, in English; the .fr.txt holds the same in French. <c>just update-expected</c> rewrites
/// both from the current compiler, to review with git diff. The first line of each file, which a person writes and
/// <c>just update-expected</c> never changes, gives the slugs of the errors that the file must give, in order, and the
/// message of an error whose slug also has a generic message: <c>// expect: unexpected-token:ExtendsFirst</c>.
/// </summary>
public sealed class SyntaxErrorTests
{
    const string Expect = "// expect: ";

    static readonly string ErrorsDirectory = Path.Combine(Expected.RepositoryRoot, "tests", "errors");

    public static TheoryData<string, string> Files()
    {
        var data = new TheoryData<string, string>();
        foreach (var file in Directory.GetFiles(ErrorsDirectory, "*.race").Select(Path.GetFileName).Order())
        foreach (var language in Languages.Supported)
            data.Add(file!, language.Name);
        return data;
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void A_broken_file_gives_its_expected_errors(string file, string language)
    {
        var text = File.ReadAllText(Path.Combine(ErrorsDirectory, file));
        var tree = SyntaxTree.Parse(text);
        Assert.Equal(text, tree.Root.ToFullString());
        var expect = text.Split('\n')[0];
        Assert.StartsWith(Expect, expect);
        var entries = expect[Expect.Length..].Split(' ');
        Assert.Equal(
            entries,
            tree.Diagnostics.Select(
                (diagnostic, i) =>
                    i < entries.Length && entries[i].Contains(':') ? $"{diagnostic.Slug}:{diagnostic.Message}" : diagnostic.Slug
            )
        );

        var culture = CultureInfo.GetCultureInfo(language);
        var actual = DiagnosticFormatter.Format(tree.Diagnostics, text, file, culture);
        var expected = Path.ChangeExtension(file, language == "en" ? ".txt" : $".{language}.txt");
        Expected.Match(Path.Combine("tests", "errors", expected), actual);
    }

    // An expected output without its broken file is left over from a file that was renamed or removed.
    [Fact]
    public void Every_expected_output_has_its_broken_file()
    {
        var sources = Directory.GetFiles(ErrorsDirectory, "*.race").Select(Path.GetFileNameWithoutExtension).ToHashSet();
        var outputs = Directory.GetFiles(ErrorsDirectory, "*.txt").Select(path => Path.GetFileName(path).Split('.')[0]);
        Assert.All(outputs, name => Assert.Contains(name, sources));
    }
}
