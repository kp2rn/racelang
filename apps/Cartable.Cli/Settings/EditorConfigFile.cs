using Cartable.Cli.Localization;
using Cartable.Syntax;

namespace Cartable.Cli.Settings;

/// <summary>
/// An <c>.editorconfig</c> as EditorConfig reads it (its specification, "File Format"): whether it is a root, its
/// sections in order, each with its pairs and where they are, and the problems that keep it from applying.
/// </summary>
internal sealed class EditorConfigFile
{
    EditorConfigFile(string path, string text) =>
        (Path, Directory, Text) = (path, System.IO.Path.GetDirectoryName(path)!, text);

    /// <summary>The full path of the file.</summary>
    public string Path { get; }

    /// <summary>The folder of the file, which its globs start from.</summary>
    public string Directory { get; }

    /// <summary>The text of the file, where its pairs and problems are; empty when it could not be read.</summary>
    public string Text { get; }

    /// <summary>Whether <c>root = true</c> stands before its first section: no file above it applies.</summary>
    public bool IsRoot { get; private set; }

    /// <summary>
    /// The sections, in the order of the file: a later one wins. A pair has its key lowercased, its value as written, and
    /// the place of each in <see cref="Text"/>.
    /// </summary>
    public List<(Glob Glob, List<(string Key, string Value, TextSpan KeySpan, TextSpan ValueSpan)> Pairs)> Sections { get; } =
    [];

    /// <summary>
    /// Why the file cannot apply: it could not be read, or a line is none of a blank line, a comment, a section or a pair.
    /// </summary>
    public List<SettingsProblem> Problems { get; } = [];

    /// <summary>A file that could not be read: <c>file-access</c> or <c>file-not-utf8</c>, for this reason.</summary>
    public static EditorConfigFile Unreadable(string path, DiagnosticDescriptor code, UiText reason)
    {
        var file = new EditorConfigFile(path, "");
        file.Problems.Add(new(path, "", null, (code, reason)));
        return file;
    }

    /// <summary>An <c>invalid-editorconfig</c> at a place of the text.</summary>
    public SettingsProblem Problem(MessageId message, TextSpan span, params MessageArgument[] arguments) =>
        new(Path, Text, new(DiagnosticCatalog.InvalidEditorConfig, message, [.. arguments], span));

    /// <summary>Reads the text of a file: each line, its spaces around it aside, is one of the four kinds.</summary>
    /// <param name="path">The full path of the file.</param>
    /// <param name="text">Its text.</param>
    /// <param name="globOf">The glob of a section name, which the files of a run share.</param>
    public static EditorConfigFile Parse(string path, string text, Func<string, Glob> globOf)
    {
        var file = new EditorConfigFile(path, text);
        List<(string, string, TextSpan, TextSpan)>? pairs = null;
        // Where each line starts in the text, a byte order mark before the first aside.
        var at = text.Length - text.TrimStart('\uFEFF').Length;
        foreach (var written in text[at..].Split('\n'))
        {
            var (line, start) = (written.Trim(), at + written.Length - written.TrimStart().Length);
            at += written.Length + 1;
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
                file.Problems.Add(file.Problem(MessageId.EditorConfigLine, new(start, line.Length)));
                continue;
            }
            // Keys are lowercased, as the specification asks; values keep their case, each key reads its own.
            var (key, value) = (line[..equals].TrimEnd(), line[(equals + 1)..].TrimStart());
            if (pairs is not null)
                pairs.Add(
                    (
                        key.ToLowerInvariant(),
                        value,
                        new(start, key.Length),
                        new(start + line.Length - value.Length, value.Length)
                    )
                );
            else if (key.Equals("root", StringComparison.OrdinalIgnoreCase))
                file.IsRoot = value.Equals("true", StringComparison.OrdinalIgnoreCase);
        }
        return file;
    }
}
