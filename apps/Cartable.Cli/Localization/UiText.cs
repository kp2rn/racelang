namespace Cartable.Cli.Localization;

/// <summary>
/// A text of the cartable command: its key in <c>Resources/Strings.resx</c>, where each language has it.
/// </summary>
internal enum UiText
{
    /// <summary>The description of cartable.</summary>
    AppDescription,

    /// <summary>The description of --lang.</summary>
    LangOption,

    /// <summary>The description of --help.</summary>
    HelpOption,

    /// <summary>The description of --version.</summary>
    VersionOption,

    /// <summary>Cartable --lang de.</summary>
    UnknownLanguage,

    /// <summary>The description of cartable fmt: a summary line, then details.</summary>
    FmtDescription,

    /// <summary>The description of cartable fmt --check.</summary>
    FmtCheckOption,

    /// <summary>The description of the paths of cartable fmt.</summary>
    FmtPathsArgument,

    /// <summary>The name of the paths in the usage line.</summary>
    FmtPathsName,

    /// <summary>The first line of a help: the command, its version, its summary.</summary>
    HelpTitle,

    /// <summary>A title of the help.</summary>
    HelpUsage,

    /// <summary>A title of the help.</summary>
    HelpCommands,

    /// <summary>A title of the help.</summary>
    HelpArguments,

    /// <summary>A title of the help.</summary>
    HelpOptions,

    /// <summary>A title of the help.</summary>
    HelpExitCodes,

    /// <summary>What stands for a command in a usage line: cartable &lt;command&gt;.</summary>
    HelpCommandName,

    /// <summary>The usage line of a command that has commands: command is cartable, or cartable and a command; translate the words between the brackets.</summary>
    HelpUsageCommand,

    /// <summary>The usage line of a command: command is cartable and the command, arguments its arguments such as &lt;paths&gt;...; translate options.</summary>
    HelpUsageArguments,

    /// <summary>The last line of the help of cartable.</summary>
    HelpMore,

    /// <summary>Exit code 0.</summary>
    ExitSuccess,

    /// <summary>Exit code 1.</summary>
    ExitFailure,

    /// <summary>Exit code 2.</summary>
    ExitUsage,

    /// <summary>Exit code 101.</summary>
    ExitBug,

    /// <summary>The label of an error: slug is its name, such as invalid-command-line, the same in every language.</summary>
    ErrorLabel,

    /// <summary>An error: label is ErrorLabel, message the text of the error.</summary>
    ErrorHeader,

    /// <summary>Cartable build, before P4.</summary>
    UnknownCommand,

    /// <summary>After a usage error.</summary>
    UsageHint,

    /// <summary>Cartable fmt --fix.</summary>
    UnknownOption,

    /// <summary>A path that does not exist.</summary>
    NoSuchPath,

    /// <summary>A file without the .race extension.</summary>
    NotRaceFile,

    /// <summary>A bug in cartable.</summary>
    InternalError,

    /// <summary>After an internal error.</summary>
    InternalErrorReport,

    /// <summary>A file cartable fmt rewrote.</summary>
    FmtFormatted,

    /// <summary>A file cartable fmt --check would rewrite.</summary>
    FmtNotFormatted,

    /// <summary>A file that could not be read or written.</summary>
    FmtCannotFormat,

    /// <summary>The {reason} of FmtCannotFormat for a file whose bytes are not UTF-8; it is never rewritten.</summary>
    FmtNotUtf8,

    /// <summary>Why cartable fmt could not read or write a file: the system refused it.</summary>
    FmtAccessDenied,

    /// <summary>Why cartable fmt could not read or write a file: it was deleted or moved meanwhile.</summary>
    FmtNotFound,

    /// <summary>Why cartable fmt could not read or write a file: another program holds it.</summary>
    FmtInUse,

    /// <summary>Why cartable fmt could not read or write a file, for any other reason.</summary>
    FmtIoError,

    /// <summary>Why cartable fmt could not format a file: a bug in cartable, which it reports before it formats the next files.</summary>
    FmtInternalError,

    /// <summary>Cartable fmt on a folder without .race files.</summary>
    FmtNoFile,

    /// <summary>After the first errors of a file that cartable fmt shows: count is the number of the others, path the file.</summary>
    FmtMoreErrors,

    /// <summary>An .editorconfig that cartable fmt could not read: path is the file, reason why, as FmtAccessDenied.</summary>
    SettingsCannotRead,

    /// <summary>The reason of SettingsCannotRead for an .editorconfig whose bytes are not UTF-8.</summary>
    SettingsNotUtf8,

    /// <summary>A line of an .editorconfig that is no section, pair or comment: path is the file, line its number.</summary>
    SettingsInvalidLine,

    /// <summary>A value of an .editorconfig that a .race file cannot follow: path, line, key, its name and its value.</summary>
    SettingsValue,

    /// <summary>A limit of an .editorconfig too large for a number: path, line, the name of the key and its value.</summary>
    SettingsTooLarge,

    /// <summary>A key of an .editorconfig with the prefix cartable_ that Cartable does not read: path, line, name, value.</summary>
    SettingsUnknownKey,

    /// <summary>A part of the summary of cartable fmt: count is a number of files.</summary>
    SummaryInternalErrors,

    /// <summary>A part of the summary of cartable fmt: count is a number of files.</summary>
    SummaryFailed,

    /// <summary>A part of the summary of cartable fmt: count is a number of files.</summary>
    SummaryErrors,

    /// <summary>A part of the summary of cartable fmt: count is a number of files.</summary>
    SummarySettings,

    /// <summary>A part of the summary of cartable fmt: count is a number of files.</summary>
    SummaryNotFormatted,

    /// <summary>A part of the summary of cartable fmt: count is a number of files.</summary>
    SummaryFormatted,

    /// <summary>The summary of cartable fmt when every file is formatted already: count is a number of files.</summary>
    SummaryUnchangedAlone,

    /// <summary>The last part of the summary of cartable fmt, after files of other parts: count is a number of files.</summary>
    SummaryUnchanged,

    /// <summary>What separates the parts of a summary, with its spaces.</summary>
    ListSeparator,

    /// <summary>The summary of a command: mark is a check mark or MarkSuccess, summary its parts, elapsed SummaryElapsed.</summary>
    SummaryLine,

    /// <summary>The time a command took.</summary>
    SummaryElapsed,

    /// <summary>After cartable fmt --check: command is cartable fmt, count the number of files to format.</summary>
    HintFormat,

    /// <summary>After cartable fmt found errors: command is cartable explain and the slug of the first one.</summary>
    HintExplain,

    /// <summary>The mark of a success where no check mark shows.</summary>
    MarkSuccess,

    /// <summary>The mark of a failure where no cross shows.</summary>
    MarkFailure,

    /// <summary>The description of cartable explain: a summary line, then details.</summary>
    ExplainDescription,

    /// <summary>The description of the code of cartable explain.</summary>
    ExplainCodeArgument,

    /// <summary>The name of the code in the usage line.</summary>
    ExplainCodeName,

    /// <summary>Cartable explain with a code that is not one: code.</summary>
    UnknownDiagnostic,

    /// <summary>The severity of a diagnostic in cartable explain: severity is error or warning.</summary>
    ExplainSeverity,

    /// <summary>The title of the code that gives the diagnostic.</summary>
    ExplainWrong,

    /// <summary>The title of the same code, fixed.</summary>
    ExplainRight,
}
