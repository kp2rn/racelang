using System.Globalization;
using BenchmarkDotNet.Attributes;
using Cartable.Syntax;

namespace Cartable.Benchmarks;

/// <summary>
/// The message of one diagnostic, which every diagnostic pays: its template found in the resources of the language,
/// then written with its values by ICU MessageFormat. The diagnostic is a common one, <c>expected-token</c>, whose value
/// "the end of the line" is a phrase that the language translates too.
/// </summary>
public class MessagesBenchmarks
{
    Diagnostic diagnostic = null!;
    CultureInfo culture = null!;
    string template = "";
    (string Name, object Value)[] values = [];

    [Params("en", "fr")]
    public string Language { get; set; } = "";

    [GlobalSetup]
    public void SetUp()
    {
        diagnostic = SyntaxTree.Parse("private const X\n").Diagnostics.Single();
        culture = Inputs.Language(Language);
        template = Messages.Template(diagnostic.Message, culture);
        values = [.. Messages.Values(diagnostic.Arguments, culture)];
    }

    // The template, from the satellite assembly of the language.
    [Benchmark]
    public string Lookup() => Messages.Template(diagnostic.Message, culture);

    // The template written with values already in the language.
    [Benchmark]
    public string Format() => Languages.Format(template, culture, values);

    // Both, with the phrase translated: what Diagnostic.GetMessage costs.
    [Benchmark]
    public string Message() => diagnostic.GetMessage(culture);
}
