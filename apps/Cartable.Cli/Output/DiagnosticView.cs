using System.Collections.Immutable;
using Cartable.Syntax;
using Spectre.Console;

namespace Cartable.Cli.Output;

/// <summary>
/// Shows a diagnostic in color, in the current UI language. Its layout comes from <see cref="DiagnosticFormatter"/>,
/// the one that tests/errors freezes, so the command line prints exactly the frozen text, colors aside.
/// </summary>
internal static class DiagnosticView
{
    public static void Write(IAnsiConsole console, ImmutableArray<DiagnosticLine> lines)
    {
        foreach (var line in lines)
        {
            (string, Style)[] pieces = [.. line.Pieces.Select(piece => (piece.Text, StyleOf(piece.Style)))];
            // The message, a help and a note read the way the language does; the location and the source are code.
            if (line.Pieces.Any(piece => piece.Style is DiagnosticStyle.Message or DiagnosticStyle.Note))
                console.WriteParts(pieces);
            else
                console.WriteCode(pieces);
        }
        console.WriteLine();
    }

    internal static Style StyleOf(DiagnosticStyle style) =>
        style switch
        {
            DiagnosticStyle.Error => Theme.Error,
            DiagnosticStyle.Warning => Theme.Attention,
            DiagnosticStyle.Message => Theme.Strong,
            DiagnosticStyle.Gutter => Theme.Frame,
            DiagnosticStyle.Code => Theme.Muted,
            _ => Theme.Plain,
        };
}
