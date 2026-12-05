namespace Cartable.Syntax;

/// <summary>A limit of <see cref="FormatOptions"/> that a formatted text can go over.</summary>
public enum StyleRule
{
    /// <summary>A line wider than <see cref="FormatOptions.MaxLineLength"/>, which no rule could break.</summary>
    LineTooLong,

    /// <summary>A function or an <c>init</c> with more parameters than <see cref="FormatOptions.MaxParameters"/>.</summary>
    TooManyParameters,

    /// <summary>A block nested deeper inside its function than <see cref="FormatOptions.MaxNesting"/>.</summary>
    NestedTooDeep,
}
