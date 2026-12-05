using BenchmarkDotNet.Attributes;
using Cartable.Syntax;

namespace Cartable.Benchmarks;

/// <summary>The whole pipeline through the public API, on the examples: what the stages cost together.</summary>
public class PipelineBenchmarks
{
    string text = "";

    [Params(Source.Examples100K, Source.Examples1M, Source.Examples10M)]
    public Source Source { get; set; }

    [GlobalSetup]
    public void SetUp() => text = Inputs.Text(Source);

    // Lexer, layout, parser, the diagnostics in source order and the root of the red tree.
    [Benchmark]
    public int Parse() => SyntaxTree.Parse(text).Diagnostics.Length;

    // What `cartable fmt --check` does with the text of a file that passes.
    [Benchmark]
    public string? ParseAndFormat() => Formatter.Format(SyntaxTree.Parse(text));
}
