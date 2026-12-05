using Xunit;

namespace Cartable.Syntax.Tests;

public sealed class FormatterTests
{
    // Every test also checks that formatting is stable: the canonical form formats to itself.
    static string Format(string source, FormatOptions? options = null) => FormatWithFindings(source, options).Text;

    static FormattedText FormatWithFindings(string source, FormatOptions? options = null)
    {
        options ??= FormatOptions.Default;
        var formatted = Formatter.Format(SyntaxTree.Parse(source), options);
        Assert.NotNull(formatted);
        Assert.Equal(formatted.Text, Formatter.Format(SyntaxTree.Parse(formatted.Text), options)?.Text);
        return formatted;
    }

    [Theory]
    [InlineData(
        "private fn  main( )\n    x is(1+2 )*-3\n    print( x )\n",
        "private fn main()\n    x is (1 + 2) * -3\n    print(x)\n"
    )]
    [InlineData("private const X is xs[ 1 : n ] else ys [0]\n", "private const X is xs[1:n] else ys[0]\n")]
    [InlineData("private const X is \"a { b }{c:.2} d\"\n", "private const X is \"a {b}{c:.2} d\"\n")]
    [InlineData("use std . time . { now , Instant }\n", "use std.time.{now, Instant}\n")]
    [InlineData(
        "private fn f ( x : int , y : Map < text , int [ ] > ) : int ? ! E\n    pass\n",
        "private fn f(x: int, y: Map<text, int[]>): int? ! E\n    pass\n"
    )]
    [InlineData(
        "private const X is Point( x : 1 , y:2 ) |> map( lambda p=>p.x )\n",
        "private const X is Point(x: 1, y: 2) |> map(lambda p => p.x)\n"
    )]
    [InlineData("private const X is [ 1 , 2 , ]\n", "private const X is [1, 2]\n")]
    [InlineData("private const X is  a   xor b if  c else  d\n", "private const X is a xor b if c else d\n")]
    [InlineData("private fn f(n: int  is  1)\n    pass\n", "private fn f(n: int is 1)\n    pass\n")]
    [InlineData("public class A\n    static private const X is 1\n", "public class A\n    private static const X is 1\n")]
    [InlineData(
        "public class A\n    atomic shared lazy readonly partial override virtual sealed abstract static protected x: int\n",
        "public class A\n    protected static abstract sealed virtual override partial readonly lazy shared atomic x: int\n"
    )]
    [InlineData("private fn main()\r\n    pass\r\n", "private fn main()\n    pass\n")]
    [InlineData("private const X is cloneof(a + b)\n", "private const X is cloneof (a + b)\n")]
    [InlineData("private const X is  copyof   a  +  original  b\n", "private const X is copyof a + original b\n")]
    public void Spaces_inside_a_line(string source, string expected) => Assert.Equal(expected, Format(source));

    [Fact]
    public void Indentation_comes_from_the_blocks()
    {
        Assert.Equal(
            "private fn main()\n    if true\n        print(1)\n    else\n        print(2)\n",
            Format("private fn main()\n  if true\n         print(1)\n  else\n   print(2)\n")
        );
    }

    [Fact]
    public void A_chain_goes_on_at_its_level_after_a_call_of_several_lines()
    {
        const string source = "private fn main()\n    x is xs\n        |> f(\n            1,\n        )\n        |> g()\n";
        Assert.Equal(source, Format(source));
    }

    [Fact]
    public void Blank_lines()
    {
        Assert.Equal(
            """
            private struct Point
                public x: float

                public y: float
                public length: float is x

            private fn main()
                a is 1

                b is 2

            """,
            Format(
                """


                private struct Point
                    public x: float

                    public y: float
                    public length: float is x
                private fn main()

                    a is 1


                    b is 2



                """
            )
        );
    }

    [Fact]
    public void A_list_over_several_lines_has_one_element_per_line_and_a_trailing_comma()
    {
        Assert.Equal(
            "private const X is f(\n    1,\n    [2, 3],\n    g(\n        4,\n    ),\n)\n",
            Format("private const X is f(1,\n        [2, 3], g(4\n  ))\n")
        );
    }

    [Fact]
    public void Chain_lines_and_lines_inside_brackets_keep_their_breaks()
    {
        Assert.Equal(
            "private fn f()\n    r is xs\n        |> sorted()\n        |> take(3)\n    n is (\n        a + b\n        + c\n    )\n",
            Format(
                "private fn f()\n    r is xs\n            |> sorted()\n     |> take(3)\n    n is (\n  a + b\n            + c\n                )\n"
            )
        );
    }

    [Fact]
    public void Comments_stay_with_their_line()
    {
        Assert.Equal(
            "private fn main()\n    // Start.\n    a is 1   // one\n    print(a)\n\n// The end.\n",
            Format("private fn main()\n        // Start.\n    a is 1   // one   \n    print(a)\n\n\n// The end.\n")
        );
    }

    [Fact]
    public void A_tab_before_a_comment_becomes_a_space() =>
        Assert.Equal("private const X is 1 // one\n", Format("private const X is 1\t// one\n"));

    [Fact]
    public void Doc_tags_line_up()
    {
        Assert.Equal(
            """
            /// Removes units.
            ///
            /// @param name      The product.
            /// @param quantity  How many.
            /// @returns         A copy.
            /// @fails NotFound    If it is missing.
            /// @fails OutOfStock  If there are not enough.
            ///
            /// @example Selling
            /// ```race
            /// @not_a_tag    kept
            /// ```
            public fn take(name: text, quantity: int): Product ! StockError
                pass

            """,
            Format(
                """
                /// Removes units.
                ///
                /// @param name The product.
                /// @param   quantity    How many.
                /// @returns A copy.
                /// @fails NotFound If it is missing.
                /// @fails OutOfStock If there are not enough.
                ///
                /// @example Selling
                /// ```race
                /// @not_a_tag    kept
                /// ```
                public fn take(name: text, quantity: int): Product ! StockError
                    pass

                """
            )
        );
    }

    [Fact]
    public void The_module_comment_is_a_group_of_its_own()
    {
        Assert.Equal(
            "module Shop\n\n//! The shop.\n\nuse std.fs\nuse std.env\n\npublic const X is 1\npublic const Y is 2\n",
            Format("module Shop\n//! The shop.\nuse std.fs\n\nuse std.env\npublic const X is 1\n\npublic const Y is 2\n")
        );
    }

    [Fact]
    public void A_fallback_that_leaves_has_one_space_after_else() =>
        Assert.Equal(
            "private fn f()\n    x is g() else return 0\n    y is h() else break\n",
            Format("private fn f()\n    x is g( ) else  return 0\n    y is h()  else break\n")
        );

    // A hole that spans lines is kept too: its lines belong to the text. CRLF is read as LF there as anywhere.
    [Theory]
    [InlineData("private fn f(): text\n    return \"\"\"\n        a  {x}\n\n          b\n        \"\"\"\n")]
    [InlineData("private fn main()\n    x is \"\"\"\n        a {f(\n            1,\n            2)} b\n        \"\"\"\n")]
    public void Multi_line_text_is_kept_as_written(string source)
    {
        Assert.Equal(source, Format(source));
        Assert.Equal(source, Format(source.Replace("\n", "\r\n", StringComparison.Ordinal)));
    }

    // `{{` and `}}` are braces of the text: a hole that starts or ends with a map keeps a space there.
    [Theory]
    [InlineData("print(\"user: { {name: age} }\")", "print(\"user: { {name: age} }\")")]
    [InlineData("x is \"{ {1: 2}[1] }\"", "x is \"{ {1: 2}[1]}\"")]
    [InlineData("x is \"a{{{ b }}}\"", "x is \"a{{{b}}}\"")]
    public void A_hole_that_starts_with_a_map_stays_a_hole(string line, string expected) =>
        Assert.Equal($"private fn f()\n    {expected}\n", Format($"private fn f()\n    {line}\n"));

    // A chain is a tree as deep as it is long, and generated code writes chains of thousands of links. Without a limit
    // its line stays; with one, a chain of calls goes one call per line, and a sum, which no rule breaks, stays.
    [Theory]
    [InlineData(" + 1")]
    [InlineData(".b()")]
    public void A_long_chain_is_formatted(string link)
    {
        var source = $"private const X is a{string.Concat(Enumerable.Repeat(link, 20_000))}\n";
        Assert.Equal(source, Format(source, new() { MaxLineLength = null }));
        Assert.Equal(link == ".b()" ? source.Replace(".b()", "\n    .b()", StringComparison.Ordinal) : source, Format(source));
    }

    // Format checks its text against its source: spaces, a last comma, the order of modifiers and CRLF in a text may
    // change, a token or a comment may not, and the text reads without errors.
    [Theory]
    [InlineData("private const X is f(a,)\n", "private const X is f(a)\n", true)]
    [InlineData("public class A\n    static private const X is 1\n", "public class A\n    private static const X is 1\n", true)]
    [InlineData("private const X is \"\"\"\r\n    a\r\n    \"\"\"\r\n", "private const X is \"\"\"\n    a\n    \"\"\"\n", true)]
    [InlineData(
        "/// @param a  The a.\nprivate fn f(a: int)\n    pass\n",
        "/// @param a The a.\nprivate fn f(a: int)\n    pass\n",
        true
    )]
    [InlineData("private const X is \"{ {a: b} }\"\n", "private const X is \"{{a: b}}\"\n", false)]
    [InlineData("private const X is f(a, b)\n", "private const X is f(b, a)\n", false)]
    [InlineData("private const X is 1 // one\n", "private const X is 1\n", false)]
    [InlineData("private fn f()\n    pass\n", "private fn f()\n\tpass\n", false)]
    public void Format_checks_that_its_text_reads_as_the_source(string source, string formatted, bool same) =>
        Assert.Equal(same, Formatter.SameCode(SyntaxTree.Parse(source), SyntaxTree.Parse(formatted)));

    // Format gives its text through Checked: a text that reads otherwise than its source is a bug, never given.
    [Fact]
    public void A_formatted_text_is_given_only_if_it_reads_as_its_source()
    {
        var tree = SyntaxTree.Parse("private const X is  \"{ {a: b} }\"\n");
        Assert.Equal("private const X is \"{ {a: b} }\"\n", Formatter.Checked(tree, "private const X is \"{ {a: b} }\"\n"));
        Assert.Throws<InvalidOperationException>(() => Formatter.Checked(tree, "private const X is \"{{a: b}}\"\n"));
    }

    [Fact]
    public void An_empty_file_stays_empty() => Assert.Equal("", Format(""));

    [Fact]
    public void A_file_with_errors_is_not_formatted() =>
        Assert.Null(Formatter.Format(SyntaxTree.Parse("private fn main()\n    x: int = 1\n")));
}
