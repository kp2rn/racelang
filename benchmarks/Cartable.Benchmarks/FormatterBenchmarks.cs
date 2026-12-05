using BenchmarkDotNet.Attributes;
using Cartable.Syntax;

namespace Cartable.Benchmarks;

/// <summary>
/// The formatter on a parsed tree. A text that changes is checked: the formatter parses its own output again and
/// compares it with its source, which a text already in canonical form skips.
/// </summary>
public class FormatterBenchmarks
{
    SyntaxTree canonical = null!;
    SyntaxTree changing = null!;

    [Params(
        Source.Examples100K,
        Source.Examples1M,
        Source.Examples10M,
        Source.LongList,
        Source.DeepNesting,
        Source.DocTags,
        Source.ManyDeclarations
    )]
    public Source Source { get; set; }

    [GlobalSetup]
    public void SetUp()
    {
        canonical = SyntaxTree.Parse(Inputs.Text(Source));
        changing = SyntaxTree.Parse(Inputs.Widen(canonical.Text));
        if (!changing.Diagnostics.IsEmpty)
            throw new InvalidOperationException($"The widened {Source} has errors: the formatter would not run.");
    }

    // `cartable fmt --check` on a file that passes.
    [Benchmark]
    public string? AlreadyFormatted() => Formatter.Format(canonical);

    // `cartable fmt` on a file it rewrites: the same source with wider spaces, formatted, then checked.
    [Benchmark]
    public string? Changing() => Formatter.Format(changing);

    // The check alone: the canonical text parsed again and compared with the source it came from.
    [Benchmark]
    public string Check() => Formatter.Checked(changing, canonical.Text);
}
