using System.CommandLine.Parsing;
using System.IO.Enumeration;
using Cartable.Cli.Localization;
using Cartable.Syntax;

namespace Cartable.Cli.Files;

/// <summary>The <c>.race</c> files that the paths of a command name, and how the output shows a path.</summary>
internal static class SourceFiles
{
    public const string Extension = ".race";

    // Every file, hidden or not, in every folder the user may read: names that start with a dot are skipped below, the
    // same way on every system. `.race` matches in any case, on Linux too, as a file named on the command line does.
    static readonly EnumerationOptions Search = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = 0,
    };

    /// <summary>
    /// Each file as given, and the <c>.race</c> files of each folder, searched recursively in a stable order. Files and
    /// folders whose name starts with a dot, such as <c>.race</c> and <c>.git</c>, are skipped, and so are links to
    /// folders. <paramref name="folders"/> learns, of each folder whose entries the search lists, whether one of them is an
    /// <c>.editorconfig</c>: the settings of its files then need no look of their own.
    /// </summary>
    public static IEnumerable<string> Find(IEnumerable<string> paths, Action<string, bool>? folders = null) =>
        paths.SelectMany(path => File.Exists(path) ? [path] : FilesOf(path, folders)).Distinct();

    // The search lists the entries of a folder together: whether one is an .editorconfig is known at the next folder.
    static List<string> FilesOf(string path, Action<string, bool>? folders)
    {
        var (folder, settings) = ((string?)null, false);
        var files = new FileSystemEnumerable<string>(path, (ref entry) => entry.ToSpecifiedFullPath(), Search)
        {
            ShouldIncludePredicate = (ref entry) =>
            {
                if (folders is not null && !entry.Directory.SequenceEqual(folder))
                {
                    if (folder is not null)
                        folders(folder, settings);
                    (folder, settings) = (entry.Directory.ToString(), false);
                }
                // In any case: the settings then look on the disk, which reads the name as the system does.
                settings |= !entry.IsDirectory && entry.FileName.Equals(".editorconfig", StringComparison.OrdinalIgnoreCase);
                return !entry.IsDirectory && entry.FileName.EndsWith(Extension, StringComparison.OrdinalIgnoreCase);
            },
            // A link to a folder can lead outside the folder given, or back into it. Other reparse points, such as the
            // folders of OneDrive, are folders like any other.
            ShouldRecursePredicate = (ref entry) =>
                (entry.Attributes & FileAttributes.ReparsePoint) == 0 || entry.ToFileSystemInfo().LinkTarget is null,
        }
            .Where(file => !Path.GetRelativePath(path, file).Split(Path.DirectorySeparatorChar).Any(IsHidden))
            .Order(StringComparer.Ordinal)
            .ToList();
        if (folder is not null)
            folders?.Invoke(folder, settings);
        return files;
    }

    /// <summary>
    /// Reports, as command-line errors, an option that is not one, a path that does not exist, and a file that is not a
    /// <c>.race</c> file, which a command would otherwise read, or rewrite, as Race.
    /// </summary>
    public static void Validate(ArgumentResult result)
    {
        foreach (var token in result.Tokens.Select(token => token.Value))
        {
            if (token.StartsWith('-'))
                CartableApp.AddError(
                    result,
                    DiagnosticCatalog.InvalidCommandLine,
                    Ui.Text(UiText.UnknownOption, ("option", token))
                );
            else if (File.Exists(token) && !token.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
                CartableApp.AddError(result, DiagnosticCatalog.InvalidPath, Ui.Text(UiText.NotRaceFile, ("path", token)));
            else if (!File.Exists(token) && !Directory.Exists(token))
                CartableApp.AddError(result, DiagnosticCatalog.InvalidPath, Ui.Text(UiText.NoSuchPath, ("path", token)));
        }
    }

    /// <summary>A path relative to the current folder when it is inside it, as the user would type it.</summary>
    public static string Display(string path)
    {
        var relative = Path.GetRelativePath(Environment.CurrentDirectory, Path.GetFullPath(path));
        return relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative) ? path : relative;
    }

    static bool IsHidden(string segment) => segment.StartsWith('.') && segment is not ("." or "..");
}
