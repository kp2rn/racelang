namespace Cartable.Benchmarks;

/// <summary>
/// A source that the benchmarks read (<see cref="Inputs"/>): the golden examples repeated up to a size, so that a slope
/// can be read, and shapes of about a megabyte that each stress one path.
/// </summary>
public enum Source
{
    /// <summary>The examples, one after the other, up to 100 KB.</summary>
    Examples100K,

    /// <summary>The examples up to 1 MB.</summary>
    Examples1M,

    /// <summary>The examples up to 10 MB.</summary>
    Examples10M,

    /// <summary>One list literal of many elements: a node with many children.</summary>
    LongList,

    /// <summary>Lines of brackets nested as deep as the parser takes in a function.</summary>
    DeepNesting,

    /// <summary>One doc comment of many <c>@param</c> tags, which the formatter aligns.</summary>
    DocTags,

    /// <summary>Many one-line constants.</summary>
    ManyDeclarations,

    /// <summary>A function with an error on each line; the only source with errors.</summary>
    ErrorPerLine,
}
