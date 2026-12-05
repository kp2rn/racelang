namespace Cartable.Cli.Commands.Fmt;

/// <summary>What <c>cartable fmt</c> did with a file.</summary>
internal enum FileOutcome
{
    /// <summary>Already in canonical form.</summary>
    Unchanged,

    /// <summary>Rewritten in canonical form.</summary>
    Formatted,

    /// <summary>Not in canonical form, and left as it is because of <c>--check</c>.</summary>
    NotFormatted,

    /// <summary>Has errors, shown, and left as it is: only a whole tree is formatted.</summary>
    HasErrors,

    /// <summary>Governed by an <c>.editorconfig</c> that cannot apply, whose problems are shown: left as it is.</summary>
    BadSettings,

    /// <summary>Could not be read or written, for example without the permission to: left as it is.</summary>
    Failed,

    /// <summary>Stopped by a bug in cartable, reported: left as it is, and the next files are formatted.</summary>
    InternalError,
}
