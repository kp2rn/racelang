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
    /// <summary>The most spaces of a level: more would make lines that no screen shows.</summary>
    public const int MaxIndentSize = 16;

    // The .editorconfig files of each folder, the closest first.
    readonly Dictionary<string, List<EditorConfigFile>> chains = [];

    /// <summary>The options of a <c>.race</c> file, or why one of its <c>.editorconfig</c> files cannot apply.</summary>
    public (FormatOptions Options, List<SettingsProblem> Problems) For(string path)
    {
        var full = Path.GetFullPath(path);
        var chain = ChainOf(Path.GetDirectoryName(full)!);
        var problems = chain.SelectMany(file => file.Problems).ToList();
        if (problems.Count > 0)
            return (FormatOptions.Default, problems);
        // Each key takes its last value: the files from the farthest, the sections of each in order.
        var values = new Dictionary<string, (string Value, string File, int Line)>();
        for (var i = chain.Count - 1; i >= 0; i--)
        {
            var relative = Path.GetRelativePath(chain[i].Directory, full).Replace(Path.DirectorySeparatorChar, '/');
            foreach (var (glob, pairs) in chain[i].Sections)
                if (glob.IsMatch(relative))
                    foreach (var (key, value, line) in pairs)
                        values[key] = (value, chain[i].Path, line);
        }
        return Resolve(values);
    }

    List<EditorConfigFile> ChainOf(string directory)
    {
        if (chains.TryGetValue(directory, out var chain))
            return chain;
        var file = Read(Path.Combine(directory, ".editorconfig"));
        var parent = Path.GetDirectoryName(directory);
        var above = file is { IsRoot: true } || parent is null ? [] : ChainOf(parent);
        chain = file is null ? above : [file, .. above];
        chains[directory] = chain;
        return chain;
    }

    // A file that cannot be read stands as a problem: a setting it may hold cannot be ignored.
    static EditorConfigFile? Read(string path)
    {
        try
        {
            return File.Exists(path) ? EditorConfigFile.Parse(path, TextFiles.ReadUtf8(path)) : null;
        }
        catch (DecoderFallbackException)
        {
            return EditorConfigFile.Unreadable(path, UiText.SettingsNotUtf8);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return EditorConfigFile.Unreadable(path, TextFiles.Reason(exception));
        }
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
    // it cannot honour is a problem, and `unset` gives the default back; every other key is for other tools.
    static (FormatOptions Options, List<SettingsProblem> Problems) Resolve(
        Dictionary<string, (string Value, string File, int Line)> values
    )
    {
        var options = FormatOptions.Default;
        var problems = new List<SettingsProblem>();
        foreach (var (key, (written, file, line)) in values)
        {
            var value = written.ToLowerInvariant();
            if (value != "unset" && !Apply(ref options, key, value))
                problems.Add(new(file, line, SettingsProblemKind.Value, key, written));
        }
        return (
            options,
            [.. problems.OrderBy(problem => problem.Path, StringComparer.Ordinal).ThenBy(problem => problem.Line)]
        );
    }

    // Whether Cartable honours the value of a key: a key of Fixed must have the value of a Race file, and a size or a
    // limit is taken, a limit being a number or `off`.
    static bool Apply(ref FormatOptions options, string key, string value)
    {
        var number = Whole(value);
        switch (key)
        {
            case var _ when Fixed.TryGetValue(key, out var only):
                return value == only;
            case "indent_size":
                if (number is not { } size || size > MaxIndentSize)
                    return false;
                options = options with { IndentSize = size };
                return true;
            case "max_line_length" or "cartable_max_parameters" or "cartable_max_nesting":
                if (number is null && value != "off")
                    return false;
                options = key switch
                {
                    "max_line_length" => options with { MaxLineLength = number },
                    "cartable_max_parameters" => options with { MaxParameters = number },
                    _ => options with { MaxNesting = number },
                };
                return true;
            default:
                return true;
        }
    }

    // A whole number from 1, written with digits only.
    static int? Whole(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= 1 ? number : null;
}
