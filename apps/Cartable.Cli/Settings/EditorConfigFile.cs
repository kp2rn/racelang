namespace Cartable.Cli.Settings;

/// <summary>
/// An <c>.editorconfig</c> as EditorConfig reads it (its specification, "File Format"): whether it is a root, its
/// sections in order, each with its pairs and their lines, and the problems that keep it from applying.
/// </summary>
internal sealed class EditorConfigFile
{
    EditorConfigFile(string path) => (Path, Directory) = (path, System.IO.Path.GetDirectoryName(path)!);

    /// <summary>The full path of the file.</summary>
    public string Path { get; }

    /// <summary>The folder of the file, which its globs start from.</summary>
    public string Directory { get; }

    /// <summary>Whether <c>root = true</c> stands before its first section: no file above it applies.</summary>
    public bool IsRoot { get; private set; }

    /// <summary>The sections, in the order of the file: a later one wins.</summary>
    public List<(Glob Glob, List<(string Key, string Value, int Line)> Pairs)> Sections { get; } = [];

    /// <summary>
    /// Why the file cannot apply: it could not be read, or a line is none of a blank line, a comment, a section or a pair.
    /// </summary>
    public List<SettingsProblem> Problems { get; } = [];

    /// <summary>A file that could not be read, for this reason.</summary>
    public static EditorConfigFile Unreadable(string path, Localization.UiText reason)
    {
        var file = new EditorConfigFile(path);
        file.Problems.Add(new(path, 0, SettingsProblemKind.Unreadable, Reason: reason));
        return file;
    }

    /// <summary>Reads the text of a file: each line, its spaces around it aside, is one of the four kinds.</summary>
    /// <param name="path">The full path of the file.</param>
    /// <param name="text">Its text.</param>
    /// <param name="globOf">The glob of a section name, which the files of a run share.</param>
    public static EditorConfigFile Parse(string path, string text, Func<string, Glob> globOf)
    {
        var file = new EditorConfigFile(path);
        List<(string Key, string Value, int Line)>? pairs = null;
        var lines = text.TrimStart('﻿').Split('\n');
        for (var number = 1; number <= lines.Length; number++)
        {
            var line = lines[number - 1].Trim();
            if (line.Length == 0 || line[0] is '#' or ';')
                continue;
            if (line[0] == '[' && line[^1] == ']' && line.Length >= 2)
            {
                pairs = [];
                file.Sections.Add((globOf(line[1..^1]), pairs));
                continue;
            }
            var equals = line.IndexOf('=');
            if (equals <= 0)
            {
                file.Problems.Add(new(path, number, SettingsProblemKind.InvalidLine));
                continue;
            }
            // Keys are lowercased, as the specification asks; values keep their case, each key reads its own.
            var (key, value) = (line[..equals].TrimEnd().ToLowerInvariant(), line[(equals + 1)..].TrimStart());
            if (pairs is not null)
                pairs.Add((key, value, number));
            else if (key == "root")
                file.IsRoot = value.Equals("true", StringComparison.OrdinalIgnoreCase);
        }
        return file;
    }
}
