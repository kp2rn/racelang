using Xunit;

namespace Cartable.Syntax.Tests;

/// <summary>
/// The options that a project sets in its .editorconfig: the spaces of an indentation level, the line width and its
/// rules for breaking a line, and the limits whose findings the formatter gives.
/// </summary>
public sealed class FormatOptionsTests
{
    // Every test also checks that formatting is stable: the canonical form formats to itself, with the same options.
    static FormattedText Format(string source, FormatOptions options)
    {
        var formatted = Formatter.Format(SyntaxTree.Parse(source), options);
        Assert.NotNull(formatted);
        Assert.Equal(formatted.Text, Formatter.Format(SyntaxTree.Parse(formatted.Text), options)?.Text);
        return formatted;
    }

    static string Lines(params string[] lines) => string.Concat(lines.Select(line => line + "\n"));

    static FormatOptions Width(int limit) => new() { MaxLineLength = limit };

    // What each finding names: its entry, its line, the text it marks, then its value and its limit, the last two
    // arguments of its message.
    static IEnumerable<string> Describe(FormattedText formatted) =>
        formatted.Findings.Select(finding =>
            $"{finding.Slug} {formatted.Text[..finding.Span.Start].Count(c => c == '\n') + 1}"
            + $" `{formatted.Text.Substring(finding.Span.Start, finding.Span.Length)}`"
            + $" {finding.Arguments[^2].Text}/{finding.Arguments[^1].Text}"
        );

    [Fact]
    public void Indentation_has_the_spaces_of_indent_size() =>
        Assert.Equal(
            Lines("private fn main()", "  if ready", "    show(", "      a,", "    )"),
            Format(Lines("private fn main()", "    if ready", "        show(a,", "        )"), new() { IndentSize = 2 }).Text
        );

    // The parameters of a function come before its result: the first of the lists of a line breaks first.
    [Fact]
    public void A_line_too_long_breaks_its_first_list()
    {
        var formatted = Format(Lines("private fn f(first: text, second: int): Map<text, (int, int)>", "    pass"), Width(40));
        Assert.Equal(
            Lines("private fn f(", "    first: text,", "    second: int,", "): Map<text, (int, int)>", "    pass"),
            formatted.Text
        );
        Assert.Empty(formatted.Findings);
    }

    [Fact]
    public void The_outermost_list_breaks_first_then_the_inner_ones_while_the_line_is_too_long() =>
        Assert.Equal(
            Lines(
                "private fn main()",
                "    show(",
                "        compute(",
                "            alpha,",
                "            beta,",
                "            gamma,",
                "        ),",
                "        delta,",
                "    )"
            ),
            Format(Lines("private fn main()", "    show(compute(alpha, beta, gamma), delta)"), Width(30)).Text
        );

    // A pipeline breaks before each pipe, a chain of calls before the dot of each call; a chain of one call is no chain,
    // and its arguments break.
    [Fact]
    public void Pipelines_and_chains_of_calls_break_one_step_per_line() =>
        Assert.Equal(
            Lines(
                "private fn main()",
                "    names is people",
                "        |> filter(lambda p => p.ready)",
                "        |> map(lambda p => p.name)",
                "    total is shop.orders",
                "        .lines()",
                "        .filter(lambda l => l.paid)",
                "        .sum()",
                "    shop.items.push(",
                "        Item(name: name, price: price, count: 1),",
                "    )"
            ),
            Format(
                Lines(
                    "private fn main()",
                    "    names is people |> filter(lambda p => p.ready) |> map(lambda p => p.name)",
                    "    total is shop.orders.lines().filter(lambda l => l.paid).sum()",
                    "    shop.items.push(Item(name: name, price: price, count: 1))"
                ),
                Width(50)
            ).Text
        );

    // A chain holds the lists of its calls: it breaks first; one inside a list breaks after it.
    [Fact]
    public void A_chain_inside_a_list_breaks_after_the_list() =>
        Assert.Equal(
            Lines(
                "private fn main()",
                "    show(",
                "        people",
                "            |> filter(lambda p => p.ready)",
                "            |> count(),",
                "    )"
            ),
            Format(Lines("private fn main()", "    show(people |> filter(lambda p => p.ready) |> count())"), Width(44)).Text
        );

    // In the header of a block, a chain does not break outside brackets: its last step would stand where the block
    // starts. A list there breaks, and its closing bracket goes back to the line of the header.
    [Fact]
    public void A_chain_in_the_header_of_a_block_does_not_break()
    {
        var formatted = Format(
            Lines(
                "private fn main()",
                "    if xs.filter(lambda x => x.ready).map(lambda x => x.id).any()",
                "        pass",
                "    for x in people |> sorted() |> reversed()",
                "        pass"
            ),
            Width(40)
        );
        Assert.Equal(
            Lines(
                "private fn main()",
                "    if xs.filter(",
                "        lambda x => x.ready,",
                "    ).map(lambda x => x.id).any()",
                "        pass",
                "    for x in people |> sorted() |> reversed()",
                "        pass"
            ),
            formatted.Text
        );
        Assert.Equal(["line-too-long 6 `sed()` 45/40"], Describe(formatted));
    }

    // Lines join inside `<...>` only when a bracket holds it (spec 3.4).
    [Fact]
    public void Type_arguments_break_only_inside_a_bracket()
    {
        var formatted = Format(
            Lines(
                "private struct S",
                "    public pairs: Map<text, Map<text, int>>",
                "",
                "private fn f(pairs: Map<text, Map<text, int>>)",
                "    pass"
            ),
            Width(30)
        );
        Assert.Equal(
            Lines(
                "private struct S",
                "    public pairs: Map<text, Map<text, int>>",
                "",
                "private fn f(",
                "    pairs: Map<",
                "        text,",
                "        Map<text, int>,",
                "    >,",
                ")",
                "    pass"
            ),
            formatted.Text
        );
        Assert.Equal(["line-too-long 2 `p<text, int>>` 43/30"], Describe(formatted));
    }

    // A text, a comment and a condition without brackets cannot break: their lines stay, each one a finding. A comment
    // never makes the code before it break; a list or a chain past the limit does not break, nor a list of one element
    // whose element would still be too wide on a line of its own, as a text in its hole is.
    [Fact]
    public void What_no_rule_breaks_stays_and_is_a_finding()
    {
        var source = Lines(
            "private const A_LONG_NAME_FOR_A_CONSTANT is f(x)",
            "",
            "private fn main()",
            "    message is \"a text much longer than the limit\"",
            "    x is f(a) // a comment longer than the limit",
            "    if alpha and beta and gamma and delta",
            "        print(\"{compute(alpha, beta)}\")"
        );
        var formatted = Format(source, Width(30));
        Assert.Equal(source, formatted.Text);
        Assert.Equal(
            [
                "line-too-long 1 `A_CONSTANT is f(x)` 48/30",
                "line-too-long 4 `nger than the limit\"` 50/30",
                "line-too-long 5 `ger than the limit` 48/30",
                "line-too-long 6 `a and delta` 41/30",
                "line-too-long 7 ` beta)}\")` 39/30",
            ],
            Describe(formatted)
        );
    }

    // The width is counted in columns on screen: 日 takes two.
    [Fact]
    public void The_width_counts_columns_on_screen()
    {
        var formatted = Format(Lines("private const X is f(\"日本語日本\")"), Width(30));
        Assert.Equal(Lines("private const X is f(", "    \"日本語日本\",", ")"), formatted.Text);
        Assert.Empty(formatted.Findings);
        // 🚀, U+1F680, is wide too: six of them take twelve columns.
        Assert.Equal(
            Lines("private const X is f(", "    \"🚀🚀🚀🚀🚀🚀\",", ")"),
            Format(Lines("private const X is f(\"🚀🚀🚀🚀🚀🚀\")"), Width(30)).Text
        );
    }

    // No layout follows these: the command checks the values of an .editorconfig before it makes its options.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(FormatOptions.MaxIndentSize + 1)]
    public void An_indent_size_outside_its_range_is_refused(int size) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new FormatOptions { IndentSize = size });

    [Fact]
    public void A_limit_below_1_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FormatOptions { MaxLineLength = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new FormatOptions { MaxParameters = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new FormatOptions { MaxNesting = 0 });
        Assert.Null(new FormatOptions { MaxNesting = null }.MaxNesting);
    }

    [Fact]
    public void Without_a_limit_no_line_breaks()
    {
        var source = Lines("private fn main()", $"    show({string.Join(", ", Enumerable.Repeat("value", 100))})");
        Assert.Equal(source, Format(source, new() { MaxLineLength = null }).Text);
    }

    [Fact]
    public void A_function_or_an_init_with_too_many_parameters_is_a_finding()
    {
        var source = Lines(
            "private fn f(a: int, b: int, c: int)",
            "    pass",
            "",
            "public class C",
            "    public init(a: int, b: int, c: int)",
            "        pass",
            "",
            "    public fn g(a: int, b: int)",
            "        pass"
        );
        Assert.Equal(
            ["too-many-parameters 1 `f` 3/2", "too-many-parameters 5 `init` 3/2"],
            Describe(Format(source, new() { MaxParameters = 2 }))
        );
        Assert.Empty(Format(source, new() { MaxParameters = null }).Findings);
        Assert.Empty(Format(source, FormatOptions.Default).Findings);
    }

    // Each block counts one level, as its indentation does, and the arms of a `match` one more: the first block too deep
    // is the finding, not those inside it.
    [Fact]
    public void A_block_nested_too_deep_inside_its_function_is_a_finding()
    {
        var source = Lines(
            "private fn f()",
            "    if a",
            "        for x in xs",
            "            while b",
            "                if c",
            "                    pass",
            "    match code",
            "        200",
            "            go(lambda x =>",
            "                return x",
            "            )",
            "        _ => pass",
            "",
            "public class C",
            "    public fn g()",
            "        if a",
            "            pass",
            "",
            "    public size: int",
            "        get",
            "            if a",
            "                for x in xs",
            "                    pass",
            "            return 2"
        );
        // The body of an accessor is the body of its function, as a function's own is: it counts no level.
        Assert.Equal(
            ["too-many-nested-blocks 4 `while` 3/2", "too-many-nested-blocks 9 `lambda` 3/2"],
            Describe(Format(source, new() { MaxNesting = 2 }))
        );
        Assert.Empty(Format(source, new() { MaxNesting = null }).Findings);
        Assert.Empty(Format(source, FormatOptions.Default).Findings);
    }
}
