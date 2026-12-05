namespace Cartable.Syntax;

/// <summary>
/// What a project may change in the canonical form of spec 3.5, from its <c>.editorconfig</c> (docs/cli.md): the spaces
/// of a level of indentation, and the limits that <c>cartable fmt</c> keeps, each one off when null.
/// </summary>
public sealed record FormatOptions
{
    /// <summary>The options of a project that sets none.</summary>
    public static FormatOptions Default { get; } = new();

    /// <summary>The spaces of a level of indentation, <c>indent_size</c>.</summary>
    public int IndentSize { get; init; } = 4;

    /// <summary>
    /// The widest line, in columns on screen, <c>max_line_length</c>: a longer line is broken where a rule says how, or
    /// reported.
    /// </summary>
    public int? MaxLineLength { get; init; } = 128;

    /// <summary>The most parameters of a function or an <c>init</c>, <c>cartable_max_parameters</c>.</summary>
    public int? MaxParameters { get; init; } = 7;

    /// <summary>The most blocks nested inside a function, <c>cartable_max_nesting</c>.</summary>
    public int? MaxNesting { get; init; } = 5;
}
