using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Cartable.Cli.Settings;

/// <summary>
/// The name of a section of an <c>.editorconfig</c>, a glob that EditorConfig matches against paths (its specification,
/// "Glob Expressions"): <c>*</c>, <c>**</c>, <c>?</c>, <c>[name]</c>, <c>[!name]</c>, <c>{a,b}</c> and
/// <c>{n1..n2}</c>, with <c>\</c> before a character that stands for itself. A glob with a <c>/</c> is anchored at the
/// folder of its file; one without matches at any depth below it.
/// </summary>
internal sealed partial class Glob
{
    // The glob as a regular expression, translated as the C core of EditorConfig does, and the bounds of its numeric
    // ranges, which a match checks after: each range is the group of its number. Null when the expression is invalid,
    // as `[]` is: then nothing matches, as in the C core. No backtracking: a glob of an .editorconfig, whoever wrote it,
    // matches in a time linear in the path.
    readonly Regex? regex;
    readonly List<(long Low, long High)> ranges = [];

    // Most sections name a file, `[Makefile]`, or the end of a name, `[*]` and `[*.race]`: the name is compared as a
    // text, as building and running an expression costs a hundred times more.
    readonly (string Text, bool IsEnd)? name;

    Glob(Regex? regex, List<(long Low, long High)> ranges) => (this.regex, this.ranges) = (regex, ranges);

    Glob((string Text, bool IsEnd) name) => this.name = name;

    /// <summary>Whether a path below the folder of the <c>.editorconfig</c> matches, with <c>/</c> between its parts.</summary>
    public bool IsMatch(string relativePath)
    {
        if (name is var (text, isEnd))
        {
            var file = relativePath.AsSpan(relativePath.LastIndexOf('/') + 1);
            return isEnd ? file.EndsWith(text, StringComparison.Ordinal) : file.SequenceEqual(text);
        }
        if (ranges.Count == 0)
            return regex?.IsMatch("/" + relativePath) == true;
        var match = regex?.Match("/" + relativePath);
        if (match is not { Success: true })
            return false;
        for (var i = 0; i < ranges.Count; i++)
        {
            var number = match.Groups[i + 1].Value;
            // A number with a leading zero is no number of a range, as in the C core: `{1..9}` does not match `05`.
            if (number.TrimStart('+', '-') is ['0', _, ..])
                return false;
            if (
                !long.TryParse(number, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value)
                || value < ranges[i].Low
                || value > ranges[i].High
            )
                return false;
        }
        return true;
    }

    /// <summary>The glob of a section name, as its <c>.editorconfig</c> applies it.</summary>
    public static Glob Of(string section)
    {
        // A name, or `*` and the end of a name, without a character that a glob reads otherwise.
        var star = section.StartsWith('*') ? 1 : 0;
        if (section.Length > 0 && section.AsSpan(star).IndexOfAny(Special) < 0)
            return new((section[star..], star == 1));
        var pattern =
            !section.Contains('/') ? "/**/" + section
            : section.StartsWith('/') ? section
            : "/" + section;
        var ranges = new List<(long Low, long High)>();
        var expression = Translate(pattern, ranges);
        try
        {
            return new(new Regex(expression, RegexOptions.CultureInvariant | RegexOptions.NonBacktracking), ranges);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            return new(null, ranges);
        }
    }

    static readonly SearchValues<char> Special = SearchValues.Create("*?[]{}\\/");

    [GeneratedRegex(@"^[+-]?\d+\.\.[+-]?\d+$", RegexOptions.CultureInvariant)]
    private static partial Regex NumericRange();

    // ec_glob.c of the C core, character by character.
    static string Translate(string pattern, List<(long Low, long High)> ranges)
    {
        var regex = new StringBuilder("^");
        var (inBracket, braces, literalClose) = (false, 0, -1);
        // Braces that do not pair up are characters, all of them.
        var paired = Unescaped(pattern).Count(c => c == '{') == Unescaped(pattern).Count(c => c == '}');
        for (var i = 0; i < pattern.Length; i++)
        {
            var c = pattern[i];
            switch (c)
            {
                case '\\' when i + 1 < pattern.Length:
                    regex.Append(Regex.Escape(pattern[++i].ToString()));
                    break;
                case '?':
                    regex.Append("[^/]");
                    break;
                case '*' when i + 1 < pattern.Length && pattern[i + 1] == '*':
                    regex.Append(".*");
                    i++;
                    break;
                case '*':
                    regex.Append("[^/]*");
                    break;
                case '[' when inBracket:
                    regex.Append(@"\[");
                    break;
                case '[':
                    // A bracket that holds a `/` is characters, up to its `]`.
                    var close = pattern.IndexOf(']', i);
                    var end = close < 0 ? pattern.Length : close;
                    if (pattern.AsSpan(i, end - i).Contains('/'))
                    {
                        regex.Append(Regex.Escape(pattern[i..Math.Min(end + 1, pattern.Length)]));
                        i = Math.Min(end, pattern.Length - 1);
                        break;
                    }
                    inBracket = true;
                    var negated = i + 1 < pattern.Length && pattern[i + 1] == '!';
                    regex.Append(negated ? "[^" : "[");
                    i += negated ? 1 : 0;
                    break;
                case ']':
                    inBracket = false;
                    regex.Append(']');
                    break;
                case '-':
                    regex.Append(inBracket ? "-" : @"\-");
                    break;
                case '{' when !paired:
                    regex.Append(@"\{");
                    break;
                case '{':
                    // `{single}` and `{}` are characters; `{n1..n2}` is a range of numbers.
                    var closing = SingleClose(pattern, i);
                    if (closing < 0)
                    {
                        braces++;
                        regex.Append("(?:");
                    }
                    else if (NumericRange().IsMatch(pattern.AsSpan(i + 1, closing - i - 1)))
                    {
                        var bounds = pattern[(i + 1)..closing].Split("..");
                        ranges.Add((Number(bounds[0]), Number(bounds[1])));
                        regex.Append(@"([+\-]?\d+)");
                        i = closing;
                    }
                    else
                    {
                        regex.Append(@"\{");
                        literalClose = closing;
                    }
                    break;
                case '}' when !paired || i == literalClose:
                    regex.Append(@"\}");
                    break;
                case '}':
                    braces--;
                    regex.Append(')');
                    break;
                case ',':
                    regex.Append(braces > 0 ? "|" : ",");
                    break;
                case '/' when pattern.AsSpan(i).StartsWith("/**/"):
                    regex.Append("(?:/|/.*/)");
                    i += 3;
                    break;
                default:
                    regex.Append(char.IsAsciiLetterOrDigit(c) ? c.ToString() : Regex.Escape(c.ToString()));
                    break;
            }
        }
        return regex.Append('$').ToString();
    }

    // The characters of a glob that no `\` escapes.
    static IEnumerable<char> Unescaped(string pattern)
    {
        for (var i = 0; i < pattern.Length; i++)
            if (pattern[i] == '\\')
                i++;
            else
                yield return pattern[i];
    }

    // The `}` of a brace at `open` that holds no comma before it, or -1: a choice, or a brace never closed.
    static int SingleClose(string pattern, int open)
    {
        for (var i = open + 1; i < pattern.Length; i++)
        {
            if (pattern[i] == '\\')
                i++;
            else if (pattern[i] == ',')
                return -1;
            else if (pattern[i] == '}')
                return i;
        }
        return -1;
    }

    // A bound of a range, which saturates rather than overflow.
    static long Number(string text) =>
        long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number
        : text.StartsWith('-') ? long.MinValue
        : long.MaxValue;
}
