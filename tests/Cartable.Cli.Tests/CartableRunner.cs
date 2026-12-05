using System.Globalization;
using Cartable.Cli.Output;
using Cartable.Tests;

namespace Cartable.Cli.Tests;

/// <summary>
/// Runs the cartable command in the test process, in a temporary folder, with plain output as in a pipe, and in English
/// unless a test gives the system another language. The folder is inside one whose <c>.editorconfig</c> is a root: one
/// that the machine has above its temporary folders, as in a home folder, would change what cartable fmt writes.
/// </summary>
public abstract class CartableRunner : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("cartable-cli-").FullName;

    protected CartableRunner()
    {
        File.WriteAllText(Path.Combine(root, ".editorconfig"), "root = true\n");
        Folder = Directory.CreateDirectory(Path.Combine(root, "work")).FullName;
    }

    protected string Folder { get; }

    public void Dispose()
    {
        Directory.Delete(root, recursive: true);
        GC.SuppressFinalize(this);
    }

    protected static (int Code, string Output, string Error) Cartable(params string[] args) =>
        CartableOn(TestCulture.English, args);

    /// <summary>cartable on a system whose language is <paramref name="system"/>.</summary>
    protected static (int Code, string Output, string Error) CartableOn(CultureInfo system, params string[] args) =>
        CartableWith(system, null, args);

    /// <summary>
    /// cartable on a system whose language is <paramref name="system"/>, with <c>CARTABLE_LANG</c> set.
    /// </summary>
    protected static (int Code, string Output, string Error) CartableWith(
        CultureInfo system,
        string? environmentLanguage,
        params string[] args
    )
    {
        var (output, error) = (new StringWriter(), new StringWriter());
        var (ui, format) = (CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture);
        (CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture) = (system, system);
        try
        {
            var code = CartableApp.Run(args, Terminal.ForWriters(output, error), environmentLanguage);
            // The console ends its lines the way of the system: compare them as LF.
            return (code, output.ToString().ReplaceLineEndings("\n"), error.ToString().ReplaceLineEndings("\n"));
        }
        finally
        {
            (CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture) = (ui, format);
        }
    }

    protected string Write(string name, string text)
    {
        var path = Path.Combine(Folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }
}
