using System.Collections.Immutable;
using System.Globalization;
using BenchmarkDotNet.Attributes;
using Cartable.Syntax;

namespace Cartable.Benchmarks;

/// <summary>
/// The layout of the diagnostics of a file with an error on each line, as the command line shows them: their message,
/// their place and their source line. The time is per diagnostic.
/// </summary>
public class DiagnosticsBenchmarks
{
    string text = "";
    ImmutableArray<Diagnostic> diagnostics;
    CultureInfo culture = null!;

    [Params("en", "fr")]
    public string Language { get; set; } = "";

    [GlobalSetup]
    public void SetUp()
    {
        text = Inputs.Text(Source.ErrorPerLine);
        diagnostics = SyntaxTree.Parse(text).Diagnostics;
        culture = Inputs.Language(Language);
    }

    [Benchmark(OperationsPerInvoke = Inputs.ErrorLines)]
    public int Layout()
    {
        var lines = 0;
        foreach (var diagnostic in diagnostics)
            lines += DiagnosticFormatter.Layout(diagnostic, text, "main.race", culture).Length;
        return lines;
    }
}
