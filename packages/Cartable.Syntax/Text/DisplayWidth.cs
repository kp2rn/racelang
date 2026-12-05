using System.Globalization;
using System.Text;

namespace Cartable.Syntax;

/// <summary>
/// How many columns of a terminal a text takes (UAX #11): two for a wide character, such as 日 or most emoji, none for a
/// combining mark or a format character, one for the others. The marks under a diagnostic and the columns of the
/// command line are aligned with it.
/// </summary>
public static class DisplayWidth
{
    /// <summary>The columns a text takes.</summary>
    /// <param name="text">A text, in UTF-16 as C# holds it.</param>
    /// <example>
    /// <code>
    /// DisplayWidth.Of("日本語"); // 6
    /// </code>
    /// </example>
    public static int Of(ReadOnlySpan<char> text)
    {
        // An ASCII character takes one column: most lines of code are ASCII, and cartable fmt measures every long line.
        if (Ascii.IsValid(text))
            return text.Length;
        var width = 0;
        foreach (var rune in text.EnumerateRunes())
            width += Of(rune);
        return width;
    }

    /// <summary>The columns one character takes: 0, 1 or 2.</summary>
    /// <param name="rune">A Unicode scalar value.</param>
    public static int Of(Rune rune) =>
        Rune.GetUnicodeCategory(rune) switch
        {
            UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Format => 0,
            _ => IsWide(rune.Value) ? 2 : 1,
        };

    // shortcut: the main Wide and Fullwidth blocks of EastAsianWidth.txt, not each code point; generate the table from
    // the Unicode data when a character shows with the wrong width.
    static readonly (int First, int Last)[] Wide =
    [
        (0x1100, 0x115F),
        (0x2E80, 0x303E),
        (0x3041, 0x33FF),
        (0x3400, 0x4DBF),
        (0x4E00, 0x9FFF),
        (0xA000, 0xA4CF),
        (0xAC00, 0xD7A3),
        (0xF900, 0xFAFF),
        (0xFE30, 0xFE4F),
        (0xFF00, 0xFF60),
        (0xFFE0, 0xFFE6),
        (0x1F300, 0x1F64F),
        (0x1F900, 0x1F9FF),
        (0x20000, 0x3FFFD),
    ];

    // A loop, not Any with a lambda: the formatter measures every line it writes, and a lambda allocated for each character.
    static bool IsWide(int c)
    {
        if (c < Wide[0].First)
            return false;
        foreach (var (first, last) in Wide)
            if (c >= first && c <= last)
                return true;
        return false;
    }
}
