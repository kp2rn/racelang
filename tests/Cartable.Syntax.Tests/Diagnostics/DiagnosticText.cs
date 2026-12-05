using System.Globalization;

namespace Cartable.Syntax.Tests;

/// <summary>What a diagnostic says in English, for tests that check a word of it.</summary>
static class DiagnosticText
{
    /// <summary>The message, then each part it has, help, note and label, one per line.</summary>
    public static string Said(Diagnostic diagnostic)
    {
        var english = CultureInfo.GetCultureInfo("en");
        return string.Join(
            "\n",
            Messages
                .Parts.Select(part => Messages.FormatPart(diagnostic.Message, part, english, diagnostic.Arguments))
                .Prepend(diagnostic.GetMessage(english))
                .OfType<string>()
        );
    }
}
