using BenchmarkDotNet.Attributes;
using Cartable.Syntax;

namespace Cartable.Benchmarks;

/// <summary>The RaceDoc reader: the doc comment of the file and of each member, read into their parts.</summary>
public class RaceDocBenchmarks
{
    CompilationUnitSyntax root = null!;
    readonly List<MemberSyntax> members = [];

    [Params(Source.Examples1M, Source.DocTags)]
    public Source Source { get; set; }

    // The members are found once: the reader is measured, not the red tree around it.
    [GlobalSetup]
    public void SetUp()
    {
        root = SyntaxTree.Parse(Inputs.Text(Source)).Root;
        var stack = new Stack<SyntaxNode>([root]);
        while (stack.TryPop(out var node))
        {
            if (node is MemberSyntax member)
                members.Add(member);
            foreach (var child in node.ChildNodes())
                stack.Push(child);
        }
    }

    [Benchmark]
    public int Read()
    {
        var tags = DocComment.OfModule(root)?.Tags.Length ?? 0;
        foreach (var member in members)
            tags += DocComment.Of(member)?.Tags.Length ?? 0;
        return tags;
    }
}
