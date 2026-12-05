using BenchmarkDotNet.Attributes;
using Cartable.Syntax;
using Cartable.Syntax.Green;

namespace Cartable.Benchmarks;

/// <summary>
/// The red tree over a parsed green tree: each run reads a new one, as a red tree already read keeps its nodes. The
/// long list and the many declarations are the nodes with many children whose reading was once quadratic.
/// </summary>
public class RedTreeBenchmarks
{
    GreenNode green = null!;

    [ParamsAllValues]
    public Source Source { get; set; }

    [GlobalSetup]
    public void SetUp() => green = SyntaxTree.Parse(Inputs.Text(Source)).Root.Green;

    // Every token, layout tokens included, with its span: its position, found from its parent's.
    [Benchmark]
    public int Tokens()
    {
        var end = 0;
        foreach (var token in SyntaxNode.CreateRed(green, null, 0).DescendantTokens())
            end = Math.Max(end, token.Span.End);
        return end;
    }

    // Every node, with its span, which goes down to its first and last tokens that have text.
    [Benchmark]
    public int Nodes()
    {
        var width = 0;
        var stack = new Stack<SyntaxNode>([SyntaxNode.CreateRed(green, null, 0)]);
        while (stack.TryPop(out var node))
        {
            width += node.Span.Length;
            foreach (var child in node.ChildNodes())
                stack.Push(child);
        }
        return width;
    }
}
