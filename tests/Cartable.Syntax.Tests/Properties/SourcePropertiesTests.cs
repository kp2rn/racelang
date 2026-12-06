using System.Text;
using Cartable.Tests;
using Xunit;

namespace Cartable.Syntax.Tests;

/// <summary>
/// Properties that hold for any source, checked on the golden examples, the cases of tests/, and variations of them
/// made from a fixed seed, so that every run checks the same texts: edits of characters, and changes that keep a valid
/// source valid, so that half the variations of a valid source reach the formatter. Reading never throws and always
/// gives back the source; every error can be shown in every language; formatting gives a source without errors that
/// formatting leaves alone, with the same tokens and comments; and the spaces of a source do not change its canonical
/// form.
/// </summary>
public sealed class SourcePropertiesTests
{
    const int VariantsPerSource = 25;

    // The folders of tests/ whose .race files are cases: broken files, syntax trees, sources to format.
    static readonly string[] CaseFolders = ["errors", "syntax", "format"];

    // Characters and words that open, close or split the constructs of Race.
    static readonly string[] Insertions =
    [
        "(",
        ")",
        "[",
        "]",
        "{",
        "}",
        "\"",
        "'",
        "\\",
        ":",
        "=",
        "<",
        ">",
        "|",
        "!",
        "?",
        ".",
        ",",
        "#",
        "@",
        "$",
        " ",
        "\t",
        "\n",
        "\r\n",
        "    ",
        "is ",
        "if ",
        "else ",
        "xor ",
        "fn ",
        "\"\"\"",
        "//",
        "///",
        "{{",
        "é",
        "日",
        "\u202E",
    ];

    // The path of each source from the root of the repository. The examples are the main.race of each folder of examples/,
    // whose target/ holds the thousands of files that cargo builds.
    static IEnumerable<string> Sources()
    {
        var root = Expected.RepositoryRoot;
        var examples = Directory
            .GetDirectories(Path.Combine(root, "examples"))
            .Select(folder => Path.Combine(folder, "main.race"))
            .Where(File.Exists);
        var cases = CaseFolders.SelectMany(folder => Directory.GetFiles(Path.Combine(root, "tests", folder), "*.race"));
        return examples.Concat(cases).Order(StringComparer.Ordinal).Select(path => Path.GetRelativePath(root, path));
    }

    static string Read(string name) => File.ReadAllText(Path.Combine(Expected.RepositoryRoot, name));

    public static TheoryData<string> SourceNames() => new(Sources());

    public static TheoryData<string> ExampleNames() =>
        new(Sources().Where(name => name.StartsWith("examples", StringComparison.Ordinal)));

    // Every other variant keeps a source valid: when the source reads without errors, the variant reaches the formatter.
    [Theory]
    [MemberData(nameof(SourceNames))]
    public void Any_variation_of_a_source_reads_shows_its_errors_and_formats(string name)
    {
        var text = Read(name);
        var random = new Random(StableSeed(name));
        var valid = Check(text);
        var reshaped = 0;
        for (var i = 0; i < VariantsPerSource; i++)
        {
            if (i % 2 == 0)
            {
                Check(Mutate(text, random));
                continue;
            }
            var variant = Reshape(text, random);
            reshaped += variant == text ? 0 : 1;
            Assert.True(Check(variant) || !valid, $"This variant of a source without errors has errors:\n{variant}");
        }
        // A reshape that gave back its source would only check the source again.
        Assert.NotEqual(0, reshaped);
    }

    // Wider spaces between tokens, and spaces at the end of lines, give back the canonical file.
    [Theory]
    [MemberData(nameof(ExampleNames))]
    public void Spaces_do_not_change_the_canonical_form_of_an_example(string name)
    {
        var text = Read(name);
        Assert.Equal(text, Formatter.Format(SyntaxTree.Parse(WidenSpaces(text))));
    }

    // Whether the text reached the formatter, as a text without errors does.
    static bool Check(string text)
    {
        var tree = SyntaxTree.Parse(text);
        Assert.Equal(text, tree.Root.ToFullString());
        foreach (var diagnostic in tree.Diagnostics)
        foreach (var language in Languages.Supported)
            Assert.NotEmpty(DiagnosticFormatter.Format(diagnostic, text, "main.race", language));

        if (Formatter.Format(tree) is not { } formatted)
            return false;
        var again = SyntaxTree.Parse(formatted);
        Assert.Empty(again.Diagnostics.Select(diagnostic => $"{diagnostic.Code} at {diagnostic.Span.Start}"));
        Assert.Equal(formatted, Formatter.Format(again));
        Assert.Equal(Significant(tree), Significant(again));
        Assert.Equal(Comments(tree), Comments(again));
        foreach (var options in (FormatOptions[])[FormatOptions.Default, Narrow])
            CheckWidth(Formatter.Format(tree, options)!, options);
        return true;
    }

    // Narrow enough that most lines of a source break, with another indentation.
    static readonly FormatOptions Narrow = new() { MaxLineLength = 40, IndentSize = 2 };

    // A text formatted within a width formats to itself, and a finding names each of its lines that is wider. Format has
    // already checked that it reads as its source.
    static void CheckWidth(FormattedText formatted, FormatOptions options)
    {
        Assert.Equal(formatted.Text, Formatter.Format(SyntaxTree.Parse(formatted.Text), options)!.Text);
        var named = formatted
            .Findings.Where(finding => finding.Descriptor == DiagnosticCatalog.LineTooLong)
            .Select(finding => formatted.Text[..finding.Span.Start].Count(c => c == '\n'))
            .ToHashSet();
        var lines = formatted.Text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
            Assert.True(
                DisplayWidth.Of(lines[i]) <= options.MaxLineLength || named.Contains(i),
                $"Line {i + 1} is wider than {options.MaxLineLength} columns, and no finding names it:\n{formatted.Text}"
            );
    }

    // The comments, doc comments aside: the formatter aligns their tags.
    static IEnumerable<string> Comments(SyntaxTree tree) =>
        tree
            .Root.DescendantTokens()
            .SelectMany(token => token.Green.LeadingTrivia.Concat(token.Green.TrailingTrivia))
            .Where(trivia => trivia.Kind == SyntaxKind.CommentTrivia)
            .Select(trivia => trivia.Text.TrimEnd());

    // The tokens the formatter keeps: all but line breaks, indentation, and the comma before a closing bracket, which
    // it adds or removes with the line breaks of a list; spec 3.5 orders the modifiers of a declaration, and a CRLF in a
    // multi-line text becomes LF.
    static List<(SyntaxKind Kind, string Text)> Significant(SyntaxTree tree)
    {
        var tokens = tree
            .Root.DescendantTokens()
            .Where(token => token.Text.Length > 0 && token.Kind is not (SyntaxKind.NewLineToken or SyntaxKind.IndentToken))
            .ToList();
        var kept = tokens
            .Where(
                (token, i) =>
                    !(
                        token.Kind == SyntaxKind.CommaToken
                        && i + 1 < tokens.Count
                        && tokens[i + 1].Kind
                            is SyntaxKind.CloseParenToken
                                or SyntaxKind.CloseBracketToken
                                or SyntaxKind.CloseBraceToken
                                or SyntaxKind.GreaterThanToken
                    )
            )
            .Select(token =>
                (
                    token.Kind,
                    token.Kind == SyntaxKind.StringTextToken
                        ? token.Text.Replace("\r\n", "\n", StringComparison.Ordinal)
                        : token.Text
                )
            )
            .ToList();
        // A run of modifiers, sorted: `static private` and `private static` are the same declaration.
        for (var start = 0; start < kept.Count; start++)
        {
            var end = start;
            while (end < kept.Count && Modifiers.Contains(kept[end].Kind))
                end++;
            if (end - start > 1)
                kept.Sort(
                    start,
                    end - start,
                    Comparer<(SyntaxKind Kind, string Text)>.Create((a, b) => a.Kind.CompareTo(b.Kind))
                );
            start = end;
        }
        return kept;
    }

    static readonly HashSet<SyntaxKind> Modifiers =
    [
        SyntaxKind.PublicKeyword,
        SyntaxKind.PrivateKeyword,
        SyntaxKind.InternalKeyword,
        SyntaxKind.ProtectedKeyword,
        SyntaxKind.StaticKeyword,
        SyntaxKind.AbstractKeyword,
        SyntaxKind.SealedKeyword,
        SyntaxKind.VirtualKeyword,
        SyntaxKind.OverrideKeyword,
        SyntaxKind.PartialKeyword,
        SyntaxKind.ReadonlyKeyword,
        SyntaxKind.LazyKeyword,
        SyntaxKind.SharedKeyword,
        SyntaxKind.AtomicKeyword,
    ];

    // One to three edits: a cut, an insertion, or a copy of a piece of the text elsewhere.
    static string Mutate(string text, Random random)
    {
        var builder = new StringBuilder(text);
        for (var edits = random.Next(1, 4); edits > 0; edits--)
        {
            var at = random.Next(builder.Length + 1);
            switch (random.Next(3))
            {
                case 0 when builder.Length > 0:
                    var start = Math.Min(at, builder.Length - 1);
                    builder.Remove(start, Math.Min(random.Next(1, 9), builder.Length - start));
                    break;
                case 1:
                    builder.Insert(at, Insertions[random.Next(Insertions.Length)]);
                    break;
                default:
                    var from = random.Next(builder.Length + 1);
                    var piece = builder.ToString(from, Math.Min(random.Next(1, 30), builder.Length - from));
                    builder.Insert(at, piece);
                    break;
            }
        }
        return builder.ToString();
    }

    // One to three changes that keep a valid source valid: CRLF line endings, two modifiers in the other order, or,
    // between two tokens outside text literals and comments, a wider space, a comment at the end of the line, a blank
    // line, or a line break inside brackets.
    static string Reshape(string text, Random random)
    {
        for (var edits = random.Next(1, 4); edits > 0; edits--)
        {
            var change = random.Next(6);
            if (change == 0)
            {
                text = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);
                continue;
            }
            var tokens = SyntaxTree.Parse(text).Root.DescendantTokens().Where(token => token.Text.Length > 0).ToList();
            var pairs = Enumerable
                .Range(1, Math.Max(0, tokens.Count - 1))
                .Where(i => Modifiers.Contains(tokens[i - 1].Kind) && Modifiers.Contains(tokens[i].Kind))
                .ToList();
            if (change == 1 && pairs.Count > 0)
            {
                var pair = pairs[random.Next(pairs.Count)];
                var (first, second) = (tokens[pair - 1].Span, tokens[pair].Span);
                text = string.Concat(
                    text[..first.Start],
                    text[second.Start..second.End],
                    text[first.End..second.Start],
                    text[first.Start..first.End],
                    text[second.End..]
                );
                continue;
            }
            var gaps = Gaps(text, tokens);
            var lineEnds = gaps.Where(gap => gap.LineBreak >= 0).ToList();
            var breaks = gaps.Where(gap => gap.Breakable).ToList();
            var spaces = gaps.Where(gap => gap.End > gap.Start).ToList();
            if (change == 2 && lineEnds.Count > 0)
                text = text.Insert(lineEnds[random.Next(lineEnds.Count)].LineBreak, " // note");
            else if (change == 3 && lineEnds.Count > 0)
                text = text.Insert(text.IndexOf('\n', lineEnds[random.Next(lineEnds.Count)].LineBreak) + 1, "\n");
            // The new line is deeper than any other: it neither ends a block nor closes the brackets around it.
            else if (change == 4 && breaks.Count > 0)
                text = text.Insert(
                    breaks[random.Next(breaks.Count)].Start,
                    "\n" + new string(' ', text.Split('\n').Max(line => line.Length - line.TrimStart(' ').Length) + 4)
                );
            else if (spaces.Count > 0)
            {
                var gap = spaces[random.Next(spaces.Count)];
                text = text.Insert(gap.LineBreak >= 0 ? gap.LineBreak : gap.End, " ");
            }
        }
        return text;
    }

    // The spaces and line breaks before each token and at the end, outside text literals, when they hold no comment:
    // where their first line break is, and whether a line break may go there: inside brackets, after an opening bracket
    // or a comma or before a closing bracket, on a line that does not open the block of a lambda.
    static List<(int Start, int End, int LineBreak, bool Breakable)> Gaps(string text, List<SyntaxToken> tokens)
    {
        var gaps = new List<(int, int, int, bool)>();
        var (brackets, texts) = (0, 0);
        for (var i = 0; i <= tokens.Count; i++)
        {
            var start = i == 0 ? 0 : tokens[i - 1].Span.End;
            var gap = text.AsSpan(start, (i == tokens.Count ? text.Length : tokens[i].Span.Start) - start);
            if (texts == 0 && !gap.Contains("//", StringComparison.Ordinal))
            {
                var lineBreak = gap.IndexOfAny('\r', '\n');
                var breakable =
                    lineBreak < 0
                    && brackets > 0
                    && i > 0
                    && i < tokens.Count
                    && (
                        tokens[i - 1].Kind
                            is SyntaxKind.OpenParenToken
                                or SyntaxKind.OpenBracketToken
                                or SyntaxKind.OpenBraceToken
                                or SyntaxKind.CommaToken
                        || tokens[i].Kind
                            is SyntaxKind.CloseParenToken
                                or SyntaxKind.CloseBracketToken
                                or SyntaxKind.CloseBraceToken
                    )
                    && !OpensBlock(text, tokens, i);
                gaps.Add((start, start + gap.Length, lineBreak < 0 ? -1 : start + lineBreak, breakable));
            }
            if (i == tokens.Count)
                break;
            brackets += tokens[i].Kind switch
            {
                SyntaxKind.OpenParenToken or SyntaxKind.OpenBracketToken or SyntaxKind.OpenBraceToken => 1,
                SyntaxKind.CloseParenToken or SyntaxKind.CloseBracketToken or SyntaxKind.CloseBraceToken => -1,
                _ => 0,
            };
            texts += tokens[i].Kind switch
            {
                SyntaxKind.StringStartToken => 1,
                SyntaxKind.StringEndToken => -1,
                _ => 0,
            };
        }
        return gaps;
    }

    // The line of token i ends with `=>`, which opens a block that must stay deeper than that line.
    static bool OpensBlock(string text, List<SyntaxToken> tokens, int i)
    {
        while (
            i + 1 < tokens.Count && text.IndexOf('\n', tokens[i].Span.End, tokens[i + 1].Span.Start - tokens[i].Span.End) < 0
        )
            i++;
        return tokens[i].Kind == SyntaxKind.FatArrowToken;
    }

    static string WidenSpaces(string text)
    {
        var builder = new StringBuilder();
        var end = 0;
        foreach (var token in SyntaxTree.Parse(text).Root.DescendantTokens().Where(token => token.Text.Length > 0))
        {
            builder.Append(Widen(text[end..token.Span.Start])).Append(token.Text);
            end = token.Span.End;
        }
        return builder.Append(Widen(text[end..])).ToString();
    }

    // A space more inside a line, or at the end of a line; comments keep the spaces before them.
    static string Widen(string gap) =>
        gap.Length == 0 || gap.Contains("//", StringComparison.Ordinal) ? gap
        : gap.Contains('\n') ? " " + gap
        : gap + " ";

    // string.GetHashCode changes with every process: the seed must not, nor change with the path separator of the system,
    // so that Windows and Linux check the same variants.
    static int StableSeed(string name) => name.Replace('\\', '/').Aggregate(17, (hash, c) => unchecked(hash * 31 + c));
}
