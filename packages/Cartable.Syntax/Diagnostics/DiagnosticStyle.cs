namespace Cartable.Syntax;

/// <summary>What a piece of a diagnostic shows, which the command line turns into a color.</summary>
public enum DiagnosticStyle
{
    /// <summary>The source line and the location.</summary>
    Plain,

    /// <summary><c>error[slug]</c>, and the <c>^</c> marks of an error.</summary>
    Error,

    /// <summary><c>warning[slug]</c>, and the <c>^</c> marks of a warning.</summary>
    Warning,

    /// <summary>The message, after the slug.</summary>
    Message,

    /// <summary>The arrow, the bars, the line numbers, the <c>-</c> marks of a second place and its label.</summary>
    Gutter,

    /// <summary>The text of a help or of a note, under the source.</summary>
    Note,

    /// <summary>The code, after the place: there to find the entry, not to read first.</summary>
    Code,
}
