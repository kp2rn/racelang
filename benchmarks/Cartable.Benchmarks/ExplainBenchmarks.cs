using BenchmarkDotNet.Attributes;
using Cartable.Cli;
using Cartable.Cli.Output;

namespace Cartable.Benchmarks;

/// <summary>
/// <c>cartable explain</c> run in the process: the command line, the entry of the catalog and its explanation.
/// </summary>
public class ExplainBenchmarks
{
    readonly Terminal terminal = Terminal.ForWriters(TextWriter.Null, TextWriter.Null);

    [Params("en", "fr")]
    public string Language { get; set; } = "";

    // A build without the texts of the language would explain in English.
    [GlobalSetup]
    public void SetUp() => Inputs.Language(Language);

    [Benchmark]
    public int Explain() => CartableApp.Run(["--lang", Language, "explain", "declare-with-is"], terminal);
}
