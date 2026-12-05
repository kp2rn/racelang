using System.Globalization;
using Cartable.Cli.Localization;
using Cartable.Syntax;
using Spectre.Console;

namespace Cartable.Cli.Output;

/// <summary>
/// The styles of the command line, in one place: red for errors, yellow for what needs attention, green for success,
/// blue for the frame of diagnostics, as in rustc and cargo. On a console without colors, every style is plain text.
/// </summary>
internal static class Theme
{
    public static readonly Style Plain = Style.Plain;
    public static readonly Style Strong = new(decoration: Decoration.Bold);
    public static readonly Style Muted = new(Color.Grey);
    public static readonly Style Error = new(Color.Red, decoration: Decoration.Bold);
    public static readonly Style Attention = new(Color.Yellow, decoration: Decoration.Bold);
    public static readonly Style Success = new(Color.Green, decoration: Decoration.Bold);
    public static readonly Style Frame = new(Color.DodgerBlue1, decoration: Decoration.Bold);
    public static readonly Style Path = new(Color.Aqua);
    public static readonly Style Command = new(Color.Aqua, decoration: Decoration.Bold);

    /// <summary>
    /// Writes one line of text made of styled pieces, aligned the way the language reads: on the right for a language
    /// written from right to left, in a terminal. The pieces wrap together, as one paragraph, when the line is longer
    /// than the window.
    /// </summary>
    public static void WriteParts(this IAnsiConsole console, params ReadOnlySpan<(string Text, Style Style)> pieces) =>
        Write(console, RightToLeft(console) ? Justify.Right : Justify.Left, pieces);

    /// <summary>Writes one line of code, such as a source line under a diagnostic: always from left to right.</summary>
    public static void WriteCode(this IAnsiConsole console, params ReadOnlySpan<(string Text, Style Style)> pieces) =>
        Write(console, Justify.Left, pieces);

    /// <summary>
    /// The pieces of a text of the language whose holes hold styled values: <c>Run {command} to format it.</c>, with the
    /// command in its own style. The template says where the holes go, so each language puts them where it needs them.
    /// A hole whose value is a list of pieces keeps their styles.
    /// </summary>
    public static List<(string Text, Style Style)> Template(
        UiText text,
        Style style,
        params ReadOnlySpan<(string Name, object Value, Style Style)> holes
    )
    {
        var arguments = new (string Name, object Value)[holes.Length];
        var styles = new Dictionary<string, (Style Style, IReadOnlyList<(string Text, Style Style)>? Pieces)>();
        for (var i = 0; i < holes.Length; i++)
        {
            var pieces = holes[i].Value as IReadOnlyList<(string Text, Style Style)>;
            arguments[i] = (holes[i].Name, pieces is null ? holes[i].Value : string.Concat(pieces.Select(piece => piece.Text)));
            styles[holes[i].Name] = (holes[i].Style, pieces);
        }
        var result = new List<(string Text, Style Style)>();
        foreach (var (part, hole) in Languages.FormatParts(Ui.Template(text), CultureInfo.CurrentUICulture, arguments))
        {
            if (hole is null)
                result.Add((part, style));
            else if (styles[hole].Pieces is { } pieces)
                result.AddRange(pieces);
            else
                result.Add((part, styles[hole].Style));
        }
        return result;
    }

    /// <summary>Writes the pieces of <see cref="Template"/> as one line.</summary>
    public static void WriteTemplate(
        this IAnsiConsole console,
        UiText text,
        Style style,
        params ReadOnlySpan<(string Name, object Value, Style Style)> holes
    ) => console.WriteParts([.. Template(text, style, holes)]);

    /// <summary>
    /// Writes an error of the command line as the compiler writes its diagnostics:
    /// <c>error[invalid-command-line]: message  1001</c>, the code muted at the end, as no place line follows.
    /// </summary>
    public static void WriteError(this IAnsiConsole console, DiagnosticDescriptor code, string message) =>
        console.WriteError(code, [(message, Strong)]);

    /// <summary>Writes an error whose message holds styled pieces, such as a path.</summary>
    public static void WriteError(
        this IAnsiConsole console,
        DiagnosticDescriptor code,
        IReadOnlyList<(string Text, Style Style)> message
    ) =>
        console.WriteParts([
            .. Template(
                UiText.ErrorHeader,
                Strong,
                ("label", Localization.Ui.Text(UiText.ErrorLabel, ("slug", code.Slug)), Error),
                ("message", message, Strong)
            ),
            (CodeSeparator + code.Code, Muted),
        ]);

    /// <summary>What separates a code from the text before it: <see cref="DiagnosticFormatter.CodeSeparator"/>.</summary>
    public const string CodeSeparator = DiagnosticFormatter.CodeSeparator;

    /// <summary>The mark of a run that succeeded, and of one that failed: a check mark and a cross where they show.</summary>
    public static (string Success, string Failure) Marks(IAnsiConsole console) =>
        console.Profile.Capabilities.Unicode
            ? ("✓", "✗")
            : (Localization.Ui.Text(Localization.UiText.MarkSuccess), Localization.Ui.Text(Localization.UiText.MarkFailure));

    // Only a terminal has a width to align on; a file or a pipe keeps every line at its start.
    static bool RightToLeft(IAnsiConsole console) =>
        CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft && console.Profile.Capabilities.Interactive;

    static void Write(IAnsiConsole console, Justify justify, ReadOnlySpan<(string Text, Style Style)> pieces)
    {
        var paragraph = new Paragraph { Justification = justify };
        foreach (var (text, style) in pieces)
            paragraph.Append(text, style);
        console.Write(paragraph);
        console.WriteLine();
    }
}
