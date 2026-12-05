namespace Cartable.Cli.Settings;

/// <summary>Why Cartable cannot apply an <c>.editorconfig</c> to a <c>.race</c> file.</summary>
internal enum SettingsProblemKind
{
    /// <summary>The file could not be read, or is not UTF-8 text.</summary>
    Unreadable,

    /// <summary>A line is none of a blank line, a comment, a section or a pair.</summary>
    InvalidLine,

    /// <summary>A value that Cartable cannot honour, for a key that it reads.</summary>
    Value,

    /// <summary>A number of digits too large for a limit, which only <c>off</c> lifts.</summary>
    TooLarge,

    /// <summary>A key with the prefix <c>cartable_</c> that Cartable does not read: a typo, most likely.</summary>
    UnknownKey,
}
