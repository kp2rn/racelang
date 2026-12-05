using System.Collections.Immutable;
using BenchmarkDotNet.Attributes;
using Cartable.Syntax;
using Cartable.Syntax.Green;

namespace Cartable.Benchmarks;

/// <summary>The parser alone: the tokens after layout into the green tree, and the syntax errors.</summary>
public class ParserBenchmarks
{
    ImmutableArray<GreenToken> tokens;

    [ParamsAllValues]
    public Source Source { get; set; }

    [GlobalSetup]
    public void SetUp() => tokens = Layout.Apply(Lexer.Lex(Inputs.Text(Source)).Tokens).Tokens;

    [Benchmark]
    public int Parse() => Parser.Parse(tokens).Root.FullWidth;
}
