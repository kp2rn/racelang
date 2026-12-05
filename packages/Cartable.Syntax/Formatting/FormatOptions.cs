namespace Cartable.Syntax;

/// <summary>
/// What a project may change in the canonical form of spec 3.5, from its <c>.editorconfig</c> (docs/cli.md): the spaces
/// of a level of indentation, and the limits that <c>cartable fmt</c> keeps, each one off when null.
/// </summary>
public sealed record FormatOptions
{
    /// <summary>The most spaces of a level: more would make lines that no screen shows.</summary>
    public const int MaxIndentSize = 16;

    /// <summary>The options of a project that sets none.</summary>
    public static FormatOptions Default { get; } = new();

    /// <summary>The spaces of a level of indentation, <c>indent_size</c>, from 1 to <see cref="MaxIndentSize"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside that range.</exception>
    public int IndentSize
    {
        get;
        init => field = value is >= 1 and <= MaxIndentSize ? value : throw new ArgumentOutOfRangeException(nameof(value));
    } = 4;

    /// <summary>
    /// The widest line, in columns on screen, <c>max_line_length</c>: a longer line is broken where a rule says how, or
    /// reported.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
    public int? MaxLineLength
    {
        get;
        init => field = AtLeastOne(value);
    } = 128;

    /// <summary>The most parameters of a function or an <c>init</c>, <c>cartable_max_parameters</c>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
    public int? MaxParameters
    {
        get;
        init => field = AtLeastOne(value);
    } = 7;

    /// <summary>The most levels of indentation inside a function, <c>cartable_max_nesting</c>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
    public int? MaxNesting
    {
        get;
        init => field = AtLeastOne(value);
    } = 5;

    static int? AtLeastOne(int? value) => value is null or >= 1 ? value : throw new ArgumentOutOfRangeException(nameof(value));
}
