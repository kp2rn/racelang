namespace Cartable.Syntax;

/// <summary>A place where a formatted text goes over a limit of <see cref="FormatOptions"/>.</summary>
/// <param name="Rule">The limit.</param>
/// <param name="Span">
/// Where, in the formatted text: the part of a line past the limit, the name of a function, the header of a block.
/// </param>
/// <param name="Value">What was measured: the columns of the line, the parameters, the depth of the block.</param>
/// <param name="Limit">The limit that <paramref name="Value"/> goes over.</param>
public sealed record StyleFinding(StyleRule Rule, TextSpan Span, int Value, int Limit);
