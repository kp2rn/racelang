using System.Globalization;
using System.Text;
using Cartable.Syntax;

namespace Cartable.Benchmarks;

/// <summary>
/// The texts that the benchmarks read, built at set-up from the golden examples, the same on every run; none is a file
/// of the repository. Each is in canonical form, so that the formatter has nothing to change, but
/// <see cref="Source.ErrorPerLine"/>.
/// </summary>
internal static class Inputs
{
    // Each shape is about a megabyte, as the middle size of the examples, so that their costs per megabyte compare.
    const int ListElements = 350_000; // `1, `, 3 bytes
    const int NestingLines = 4_000; // 263 bytes
    const int DocTagCount = 35_000; // about 30 bytes
    const int DeclarationCount = 35_000; // about 30 bytes

    /// <summary>The lines of <see cref="Source.ErrorPerLine"/>, each with one error.</summary>
    public const int ErrorLines = 75_000; // 14 bytes

    // The deepest brackets that the parser takes in a function: one more gives nesting-too-deep, its limit of 128 levels.
    const int NestingDepth = 126;

    /// <summary>The clone that holds the benchmarks, found above their binaries.</summary>
    public static string RepositoryRoot { get; } = FindRepositoryRoot();

    // Read on first use, so that the benchmarks that need no source run even when an example has errors.
    static List<string>? examples;
    static readonly Dictionary<Source, string> Texts = [];

    /// <summary>The main.race of each golden example, in the order of their folders, in canonical form.</summary>
    public static IReadOnlyList<string> Examples =>
        examples ??= [
            .. Directory
                .GetDirectories(Path.Combine(RepositoryRoot, "examples"))
                .Order(StringComparer.Ordinal)
                .Select(folder => Path.Combine(folder, "main.race"))
                .Where(File.Exists)
                .Select(path => Canonical(File.ReadAllText(path))),
        ];

    /// <summary>The size in UTF-8 of all the examples, one copy each.</summary>
    public static long ExampleBytes => Examples.Sum(example => (long)Encoding.UTF8.GetByteCount(example));

    /// <summary>The text of a source, built on first use and kept.</summary>
    public static string Text(Source source)
    {
        if (!Texts.TryGetValue(source, out var text))
            Texts[source] = text = Build(source);
        return text;
    }

    /// <summary>The size of a source in UTF-8, as its file would have it.</summary>
    public static long Bytes(Source source) => Encoding.UTF8.GetByteCount(Text(source));

    /// <summary>
    /// A language of the messages. A build without its texts, as a Native AOT build that left out a satellite assembly,
    /// would measure English in its place: it is refused.
    /// </summary>
    public static CultureInfo Language(string name)
    {
        var (culture, english) = (CultureInfo.GetCultureInfo(name), CultureInfo.GetCultureInfo("en"));
        return
            culture.Name == english.Name
            || Messages.Template(MessageId.ExpectedToken, culture) != Messages.Template(MessageId.ExpectedToken, english)
            ? culture
            : throw new InvalidOperationException($"This build has no texts in {name}: it would measure English.");
    }

    static string Build(Source source) =>
        source switch
        {
            Source.Examples100K => Repeated(100 * 1024),
            Source.Examples1M => Repeated(1024 * 1024),
            Source.Examples10M => Repeated(10 * 1024 * 1024),
            Source.LongList => Canonical($"private const X is [{string.Join(", ", Enumerable.Repeat("1", ListElements))}]\n"),
            Source.DeepNesting => Canonical(
                "private fn main()\n"
                    + string.Concat(
                        Enumerable.Repeat(
                            $"    x is {new string('[', NestingDepth)}1{new string(']', NestingDepth)}\n",
                            NestingLines
                        )
                    )
            ),
            Source.DocTags => Canonical(
                string.Concat(Enumerable.Range(0, DocTagCount).Select(i => $"/// @param p{i} text {i}\n"))
                    + "public fn f()\n    pass\n"
            ),
            Source.ManyDeclarations => Canonical(
                string.Concat(Enumerable.Range(0, DeclarationCount).Select(i => $"private const C{i} is {i}\n"))
            ),
            Source.ErrorPerLine => WithErrors(
                "private fn main()\n" + string.Concat(Enumerable.Repeat("    mut x = 1\n", ErrorLines))
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(source)),
        };

    // The examples one after the other, again and again, up to a size: as many lines as a large project has.
    static string Repeated(int bytes)
    {
        var builder = new StringBuilder(bytes + 8 * 1024);
        for (var (i, size) = (0, 0); size < bytes; i++)
        {
            var example = Examples[i % Examples.Count];
            builder.Append(example);
            size += Encoding.UTF8.GetByteCount(example);
        }
        return Canonical(builder.ToString());
    }

    /// <summary>A source as <c>cartable fmt</c> writes it; a source with errors is a mistake of the benchmarks.</summary>
    public static string Canonical(string text) =>
        Formatter.Format(SyntaxTree.Parse(text))
        ?? throw new InvalidOperationException("A source of the benchmarks has errors: it cannot be formatted.");

    static string WithErrors(string text) =>
        SyntaxTree.Parse(text).Diagnostics.Length == ErrorLines
            ? text
            : throw new InvalidOperationException($"The source with an error on each line should have {ErrorLines} errors.");

    /// <summary>
    /// The same source with a space more between two tokens, and at the end of each line, outside comments and text: the
    /// formatter changes it back. The idea of the property tests of Cartable.Syntax.Tests.
    /// </summary>
    public static string Widen(string text)
    {
        var builder = new StringBuilder(text.Length * 5 / 4);
        var end = 0;
        foreach (var token in SyntaxTree.Parse(text).Root.DescendantTokens())
        {
            if (token.Text.Length == 0)
                continue;
            builder.Append(WidenGap(text[end..token.Span.Start])).Append(token.Text);
            end = token.Span.End;
        }
        return builder.Append(WidenGap(text[end..])).ToString();
    }

    static string WidenGap(string gap) =>
        gap.Length == 0 || gap.Contains("//", StringComparison.Ordinal) ? gap
        : gap.Contains('\n') ? " " + gap
        : gap + " ";

    static string FindRepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
            if (File.Exists(Path.Combine(folder.FullName, "RaceLang.slnx")))
                return folder.FullName;
        throw new InvalidOperationException($"RaceLang.slnx not found above {AppContext.BaseDirectory}");
    }
}
