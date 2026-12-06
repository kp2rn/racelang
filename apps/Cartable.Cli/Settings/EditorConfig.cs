using System.Globalization;
using System.Text;
using Cartable.Cli.Files;
using Cartable.Cli.Localization;
using Cartable.Syntax;

namespace Cartable.Cli.Settings;

/// <summary>
/// The options of each <c>.race</c> file, from the <c>.editorconfig</c> of its folder and of each folder above it, up to
/// one with <c>root = true</c>: the lookup of EditorConfig, where a closer file and a later section win (docs/cli.md,
/// settings). Each <c>.editorconfig</c> is read once in a run.
/// </summary>
internal sealed class EditorConfig
{
    // The .editorconfig files of each folder, the closest first; and the glob of each section name, made once, as the
    // files of a project repeat their sections, `[*]` and `[*.race]`.
    readonly Dictionary<string, List<EditorConfigFile>> chains = [];
    readonly Dictionary<string, Glob> globs = [];

    // Whether a folder may hold an .editorconfig, for the folders that the search of the files has listed: a look on the
    // disk for each folder of a run of many folders took a tenth of its time. The listing compares names in any case, as
    // Windows and macOS do, and only a folder that surely holds none is spared the look, which reads the name as the
    // system does: a folder then gives the same settings whether its files are named or searched.
    readonly Dictionary<string, bool> listed = [];

    /// <summary>What the search of the files learned: whether a folder, by its full path, holds an <c>.editorconfig</c>.</summary>
    public void Listed(string folder, bool hasEditorConfig) => listed[folder] = hasEditorConfig;

    /// <summary>The options of a <c>.race</c> file, or why one of its <c>.editorconfig</c> files cannot apply.</summary>
    public (FormatOptions Options, List<SettingsProblem> Problems) For(string path)
    {
        var full = Path.GetFullPath(path);
        var chain = ChainOf(Path.GetDirectoryName(full)!);
        var problems = chain.SelectMany(file => file.Problems).ToList();
        if (problems.Count > 0)
            return (FormatOptions.Default, problems);
        // Each key takes its last value: the files from the farthest, the sections of each in order.
        var values = new Dictionary<string, (string Value, EditorConfigFile File, TextSpan KeySpan, TextSpan ValueSpan)>();
        for (var i = chain.Count - 1; i >= 0; i--)
        {
            var relative = Path.GetRelativePath(chain[i].Directory, full).Replace(Path.DirectorySeparatorChar, '/');
            foreach (var (glob, pairs) in chain[i].Sections)
                if (glob.IsMatch(relative))
                    foreach (var (key, value, keySpan, valueSpan) in pairs)
                        values[key] = (value, chain[i], keySpan, valueSpan);
        }
        return Resolve(values);
    }

    List<EditorConfigFile> ChainOf(string directory)
    {
        if (chains.TryGetValue(directory, out var chain))
            return chain;
        var path = Path.Combine(directory, ".editorconfig");
        var file = (!listed.TryGetValue(directory, out var maybe) || maybe) && File.Exists(path) ? Read(path) : null;
        var parent = Path.GetDirectoryName(directory);
        var above = file is { IsRoot: true } || parent is null ? [] : ChainOf(parent);
        chain = file is null ? above : [file, .. above];
        chains[directory] = chain;
        return chain;
    }

    // A file that cannot be read stands as a problem: a setting it may hold cannot be ignored. One that the system does
    // not find as it opens it is none: a link that leads nowhere, which File.Exists counts on Unix, or a file deleted
    // since the look.
    EditorConfigFile? Read(string path)
    {
        try
        {
            return EditorConfigFile.Parse(path, TextFiles.ReadUtf8(path), GlobOf);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (DecoderFallbackException)
        {
            return EditorConfigFile.Unreadable(path, DiagnosticCatalog.FileNotUtf8, UiText.SettingsNotUtf8);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return EditorConfigFile.Unreadable(path, DiagnosticCatalog.FileAccess, TextFiles.Reason(exception));
        }
    }

    Glob GlobOf(string section)
    {
        if (!globs.TryGetValue(section, out var glob))
            globs[section] = glob = Glob.Of(section);
        return glob;
    }

    // What a Race file is, whatever a project sets: another value of these keys would have an editor undo what cartable
    // fmt does, and cartable fmt undo what the editor does.
    static readonly Dictionary<string, string> Fixed = new()
    {
        ["indent_style"] = "space",
        ["end_of_line"] = "lf",
        ["charset"] = "utf-8",
        ["insert_final_newline"] = "true",
        ["trim_trailing_whitespace"] = "true",
    };

    // The keys that Cartable reads: those of Fixed, which it checks, the spaces of a level and the limits. A value that
    // it cannot honour is a problem, and `unset` gives the default back. A key with the prefix of Cartable that it does
    // not know is a problem whatever its value: a typo must not set nothing in silence. Every other key is for other
    // tools.
    static (FormatOptions Options, List<SettingsProblem> Problems) Resolve(
        Dictionary<string, (string Value, EditorConfigFile File, TextSpan KeySpan, TextSpan ValueSpan)> values
    )
    {
        var options = FormatOptions.Default;
        var problems = new List<SettingsProblem>();
        foreach (var (key, (written, file, keySpan, valueSpan)) in values)
        {
            if (key.StartsWith("cartable_", StringComparison.Ordinal) && key is not (MaxParameters or MaxNesting))
                problems.Add(file.Problem(MessageId.EditorConfigUnknownKey, keySpan, ("key", key)));
            else if (
                !written.Equals("unset", StringComparison.OrdinalIgnoreCase)
                && Apply(ref options, key, written) is var (message, arguments)
            )
                problems.Add(file.Problem(message, valueSpan, arguments));
        }
        return (
            options,
            [
                .. problems
                    .OrderBy(problem => problem.Path, StringComparer.Ordinal)
                    .ThenBy(problem => problem.Diagnostic!.Span.Start),
            ]
        );
    }

    const string MaxParameters = "cartable_max_parameters";
    const string MaxNesting = "cartable_max_nesting";

    // What is wrong with the value of a key, if anything, with the arguments of its message: a key of Fixed must have
    // the value of a Race file, and a size or a limit is taken, a limit being a number or `off`. A number of digits too
    // large for a limit is told so.
    static (MessageId Message, MessageArgument[] Arguments)? Apply(ref FormatOptions options, string key, string written)
    {
        var value = written.ToLowerInvariant();
        var number = Whole(value);
        switch (key)
        {
            case var _ when Fixed.TryGetValue(key, out var only):
                return value == only
                    ? null
                    : (MessageId.EditorConfigFixed, [("key", key), ("value", written), ("expected", only)]);
            case "indent_size":
                if (number is not { } size || size > FormatOptions.MaxIndentSize)
                    return (
                        MessageId.EditorConfigIndentSize,
                        [("value", written), ("most", FormatOptions.MaxIndentSize.ToString(CultureInfo.InvariantCulture))]
                    );
                options = options with { IndentSize = size };
                return null;
            case "max_line_length" or MaxParameters or MaxNesting:
                if (number is null && value != "off")
                    return (
                        value.Length > 0 && value.All(char.IsAsciiDigit) && value.Any(digit => digit != '0')
                            ? MessageId.EditorConfigTooLarge
                            : MessageId.EditorConfigLimit,
                        [("key", key), ("value", written)]
                    );
                options = key switch
                {
                    "max_line_length" => options with { MaxLineLength = number },
                    MaxParameters => options with { MaxParameters = number },
                    _ => options with { MaxNesting = number },
                };
                return null;
            default:
                return null;
        }
    }

    // A whole number from 1, written with digits only.
    static int? Whole(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= 1 ? number : null;
}
