using System.Collections.Immutable;
using BenchmarkDotNet.Attributes;
using Cartable.Syntax;
using Cartable.Syntax.Green;

namespace Cartable.Benchmarks;

/// <summary>The layout alone: the NEWLINE, INDENT and DEDENT tokens added to the tokens of the lexer.</summary>
public class LayoutBenchmarks
{
    ImmutableArray<GreenToken> tokens;

    [ParamsAllValues]
    public Source Source { get; set; }

    [GlobalSetup]
    public void SetUp() => tokens = Lexer.Lex(Inputs.Text(Source)).Tokens;

    [Benchmark]
    public int Apply() => Layout.Apply(tokens).Tokens.Length;
}
