using BenchmarkDotNet.Attributes;
using Cartable.Syntax;

namespace Cartable.Benchmarks;

/// <summary>The lexer alone: the text into tokens and their trivia.</summary>
public class LexerBenchmarks
{
    string text = "";

    [ParamsAllValues]
    public Source Source { get; set; }

    [GlobalSetup]
    public void SetUp() => text = Inputs.Text(Source);

    [Benchmark]
    public int Lex() => Lexer.Lex(text).Tokens.Length;
}
