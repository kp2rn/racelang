using System.Collections.Immutable;
using Cartable.Syntax.Green;
using Xunit;
using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax.Tests;

public sealed class LayoutTests
{
    // Every test also checks that the added tokens leave the source unchanged.
    static (ImmutableArray<GreenToken> Tokens, ImmutableArray<Diagnostic> Diagnostics) Apply(string source)
    {
        var (lexed, lexerDiagnostics) = Lexer.Lex(source);
        var (tokens, diagnostics) = Layout.Apply(lexed);
        Assert.Equal(source, string.Concat(tokens.Select(token => token.ToFullString())));
        return (tokens, [.. lexerDiagnostics, .. diagnostics]);
    }

    static SyntaxKind[] Kinds(string source) => [.. Apply(source).Tokens.Select(token => token.Kind)];

    static string[] Codes(string source) => [.. Apply(source).Diagnostics.Select(diagnostic => diagnostic.Slug)];

    [Fact]
    public void The_token_stream_of_spec_3_3() =>
        Assert.Equal(
            [
                PrivateKeyword,
                FnKeyword,
                IdentifierToken,
                OpenParenToken,
                CloseParenToken,
                NewLineToken,
                IndentToken,
                IdentifierToken,
                IsKeyword,
                IntLiteralToken,
                NewLineToken,
                IfKeyword,
                IdentifierToken,
                GreaterThanToken,
                IntLiteralToken,
                NewLineToken,
                IndentToken,
                IdentifierToken,
                OpenParenToken,
                IdentifierToken,
                CloseParenToken,
                NewLineToken,
                DedentToken,
                DedentToken,
                EndOfFileToken,
            ],
            Kinds("private fn main()\n    x is 1\n    if x > 0\n        print(x)\n")
        );

    [Fact]
    public void Blank_lines_and_comment_lines_have_no_layout() =>
        Assert.Equal(
            [
                FnKeyword,
                IdentifierToken,
                OpenParenToken,
                CloseParenToken,
                NewLineToken,
                IndentToken,
                PassKeyword,
                NewLineToken,
                DedentToken,
                EndOfFileToken,
            ],
            Kinds("fn f()\n\n        // any indentation\n    pass\n\n// end\n")
        );

    [Fact]
    public void Several_blocks_end_on_one_line_and_the_last_line_needs_no_line_break() =>
        Assert.Equal(
            [
                IdentifierToken,
                NewLineToken,
                IndentToken,
                IdentifierToken,
                NewLineToken,
                IndentToken,
                IdentifierToken,
                NewLineToken,
                DedentToken,
                DedentToken,
                IdentifierToken,
                NewLineToken,
                EndOfFileToken,
            ],
            Kinds("a\n    b\n        c\nd")
        );

    [Theory]
    [InlineData("")]
    [InlineData("// only a comment\n\n")]
    public void A_file_without_tokens_is_only_its_end(string source) => Assert.Equal([EndOfFileToken], Kinds(source));

    [Fact]
    public void Line_breaks_inside_brackets_are_ignored() =>
        Assert.Equal(
            [
                IdentifierToken,
                OpenParenToken,
                IntLiteralToken,
                CommaToken,
                IntLiteralToken,
                CommaToken,
                CloseParenToken,
                NewLineToken,
                IdentifierToken,
                NewLineToken,
                EndOfFileToken,
            ],
            Kinds("f(\n    1,\n        2,\n)\nx\n")
        );

    [Fact]
    public void A_line_that_starts_a_chain_continues_the_line_above() =>
        Assert.Equal(
            [
                IdentifierToken,
                IsKeyword,
                IdentifierToken,
                PipeToken,
                IdentifierToken,
                OpenParenToken,
                CloseParenToken,
                DotToken,
                IdentifierToken,
                NewLineToken,
                IdentifierToken,
                NewLineToken,
                EndOfFileToken,
            ],
            Kinds("r is xs\n    |> sorted()\n    .length\nprint\n")
        );

    [Fact]
    public void A_line_that_starts_with_a_fan_out_continues_the_line_above() =>
        Assert.Equal(
            [
                IdentifierToken,
                IsKeyword,
                IdentifierToken,
                FanOutToken,
                IdentifierToken,
                OpenParenToken,
                CloseParenToken,
                NewLineToken,
                EndOfFileToken,
            ],
            Kinds("r is xs\n    |*> g()\n")
        );

    [Fact]
    public void A_block_header_can_be_continued_before_its_block() =>
        Assert.Equal(
            [
                ForKeyword,
                IdentifierToken,
                InKeyword,
                IdentifierToken,
                PipeToken,
                IdentifierToken,
                OpenParenToken,
                CloseParenToken,
                NewLineToken,
                IndentToken,
                PassKeyword,
                NewLineToken,
                DedentToken,
                EndOfFileToken,
            ],
            Kinds("for x in xs\n    |> sorted()\n    pass\n")
        );

    [Theory]
    // The bracket closes on the line after the block, at any indentation, or at the end of its last line.
    [InlineData("f(lambda x =>\n    return x\n)\n")]
    [InlineData("f(lambda x =>\n    return x\n      )\n")]
    [InlineData("f(lambda x => // a comment\n\n    return x)\n")]
    public void Fat_arrow_at_end_of_line_inside_brackets_opens_a_block(string source)
    {
        Assert.Empty(Codes(source));
        Assert.Equal(
            [
                IdentifierToken,
                OpenParenToken,
                LambdaKeyword,
                IdentifierToken,
                FatArrowToken,
                NewLineToken,
                IndentToken,
                ReturnKeyword,
                IdentifierToken,
                NewLineToken,
                DedentToken,
                CloseParenToken,
                NewLineToken,
                EndOfFileToken,
            ],
            Kinds(source)
        );
    }

    [Theory]
    [InlineData("f(lambda x =>\n    g(lambda y =>\n        return y\n    )\n)\n")]
    [InlineData("f(lambda x =>\n    g(lambda y =>\n        return y\n))\n")]
    public void A_block_inside_a_block_ends_first(string source)
    {
        Assert.Empty(Codes(source));
        Assert.Equal(
            [
                IdentifierToken,
                OpenParenToken,
                LambdaKeyword,
                IdentifierToken,
                FatArrowToken,
                NewLineToken,
                IndentToken,
                IdentifierToken,
                OpenParenToken,
                LambdaKeyword,
                IdentifierToken,
                FatArrowToken,
                NewLineToken,
                IndentToken,
                ReturnKeyword,
                IdentifierToken,
                NewLineToken,
                DedentToken,
                CloseParenToken,
                NewLineToken,
                DedentToken,
                CloseParenToken,
                NewLineToken,
                EndOfFileToken,
            ],
            Kinds(source)
        );
    }

    // A block that is not indented is read as a block all the same; a line with a comma is left to the bracket, and its
    // error to the parser.
    [Theory]
    [InlineData("f(lambda x =>\nreturn x\n)\n", "invalid-block")]
    [InlineData("f(\n    lambda x =>\n    x)\n", "invalid-block")]
    [InlineData("f(\n    lambda x =>\n    x,\n)\n", "")]
    public void The_block_of_a_lambda_is_deeper_than_the_line_of_its_arrow(string source, string codes)
    {
        Assert.Equal(codes, string.Join(' ', Codes(source)));
        Assert.Equal(codes.Length > 0, Kinds(source).Contains(IndentToken));
    }

    [Theory]
    // The line after the block goes on with the bracket (`,`, `)`), or with the chain around it.
    [InlineData("f(lambda x =>\n    return x\n, lambda y =>\n    return y\n)\n", "")]
    [InlineData("f(1, [lambda x =>\n    return x\n], 2)\n", "")]
    [InlineData("r is xs\n    |> map(lambda x =>\n        return x\n    )\n    |> sum()\n", "")]
    // Indentation means nothing inside a bracket of the block, as anywhere (spec 3.4).
    [InlineData("f(lambda x =>\n    return g(\n1)\n)\n", "")]
    // A line that starts with a comma ends the block at any indentation.
    [InlineData("f(\n    lambda x =>\n        return x\n        ,\n    2)\n", "")]
    // A line deeper than the line that opened the bracket is still inside it: the parser asks for the comma.
    [InlineData("f(\n    lambda x =>\n        return x\n    1\n)\n", "")]
    // Any other line shows that the bracket was never closed: the brackets each block leaves open give one error.
    [InlineData("f(lambda x =>\n    return x\ng(1)\n", "unclosed-bracket")]
    [InlineData("f(lambda x =>\n    return x\n", "unclosed-bracket")]
    [InlineData("r is xs\n    |> map(lambda x =>\n        return x\n    |> sum()\n", "unclosed-bracket")]
    [InlineData("f(lambda x =>\n    g(x\n    return x\n)\n", "unclosed-bracket")]
    [InlineData("f(lambda x =>\n    g(lambda y =>\n        return y\nh(1)\n", "unclosed-bracket unclosed-bracket")]
    public void Joining_resumes_after_the_block_of_a_lambda(string source, string codes) =>
        Assert.Equal(codes, string.Join(' ', Codes(source)));

    // A closer of another kind closes the bracket it matches, and the error is on the bracket left open inside it, with
    // the closer as second place; a closer that matches none closes nothing.
    [Theory]
    [InlineData("ys is map([lambda x =>\n    g(x\n])\n", "g(", ")", "]")]
    [InlineData("print(xs[0)\n", "[", "]", ")")]
    [InlineData("print(f(x]\n", "print(", "))", null)]
    public void A_closer_of_another_kind_blames_the_bracket_left_open(string source, string open, string close, string? at)
    {
        var diagnostic = Assert.Single(Apply(source).Diagnostics);
        Assert.Equal(source.IndexOf(open, StringComparison.Ordinal) + open.Length - 1, diagnostic.Span.Start);
        Assert.Equal(close, diagnostic.Arguments[1].Text);
        Assert.Equal(at is null ? null : new TextSpan(source.IndexOf(at, StringComparison.Ordinal), 1), diagnostic.Related);
    }

    // The line that ends a block and the bracket around it is the second place of its error.
    [Fact]
    public void The_line_that_ends_a_block_closes_the_bracket_around_it()
    {
        const string source = "f(lambda x =>\n    return x\ng(1)\n";
        var diagnostic = Assert.Single(Apply(source).Diagnostics);
        Assert.Equal((1, new TextSpan(source.IndexOf('g'), 1)), (diagnostic.Span.Start, diagnostic.Related));
    }

    // A comma that ends the last line of a block ends the block, with one error, and separates as if it stood below.
    [Theory]
    [InlineData("f(lambda x =>\n    return x,\n1)\n")]
    [InlineData("f(lambda x =>\n    return x, // why\n\n    // and how\n1)\n")]
    public void A_comma_at_the_end_of_a_block_is_read_after_it(string source)
    {
        Assert.Equal(["invalid-lambda"], Codes(source));
        Assert.Equal(Kinds("f(lambda x =>\n    return x\n, 1)\n"), Kinds(source));
    }

    [Theory]
    [InlineData("f(lambda x =>\n    return g(x,\n1)\n)\n", "")]
    [InlineData("f(lambda x =>\n    return x,\n    1)\n", "")]
    [InlineData("f(lambda x =>\n    if x\n        return 1,\n)\n", "invalid-lambda")]
    [InlineData("f(lambda x =>\n    g(lambda y =>\n        return y,\n    ),\n)\n", "invalid-lambda invalid-lambda")]
    [InlineData("f(lambda x =>\n    return x,", "invalid-lambda unclosed-bracket")]
    public void Only_a_comma_before_the_end_of_its_block_is_reported(string source, string codes) =>
        Assert.Equal(codes, string.Join(' ', Codes(source)));

    [Fact]
    public void Multi_line_text_has_no_layout() =>
        Assert.Equal(
            [
                ReturnKeyword,
                StringStartToken,
                StringTextToken,
                StringEndToken,
                NewLineToken,
                IdentifierToken,
                NewLineToken,
                EndOfFileToken,
            ],
            Kinds("return \"\"\"\n    a\n    \"\"\"\nx\n")
        );

    [Theory]
    [InlineData("if x\n\tpass\n", "invalid-indentation")]
    [InlineData("if x\n    \tpass\n", "invalid-indentation")]
    [InlineData("if x\n    a\n  b\n", "invalid-indentation")]
    [InlineData("r is xs\n|> sorted()\n", "invalid-indentation")]
    [InlineData("if x\n    r is xs\n    |> sorted()\n", "invalid-indentation")]
    [InlineData("print(f(1)\nx is 2\n", "unclosed-bracket")]
    [InlineData("print(f(1)\nmut x is 2\n", "unclosed-bracket")]
    [InlineData("xs = [1, 2\n", "unclosed-bracket")]
    public void Layout_errors(string source, string codes) => Assert.Equal(codes.Split(' '), Codes(source));

    [Fact]
    public void A_statement_inside_brackets_closes_them()
    {
        var (tokens, diagnostics) = Apply("print(f(1\nx is 2\n");
        Assert.Equal(
            [
                IdentifierToken,
                OpenParenToken,
                IdentifierToken,
                OpenParenToken,
                IntLiteralToken,
                CloseParenToken,
                CloseParenToken,
                NewLineToken,
                IdentifierToken,
                IsKeyword,
                IntLiteralToken,
                NewLineToken,
                EndOfFileToken,
            ],
            tokens.Select(token => token.Kind)
        );
        Assert.Equal("", tokens[5].Text);
        // One error, at the first bracket left open, names both closers.
        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal((5, "))"), (diagnostic.Span.Start, diagnostic.Arguments[1].Text));
    }

    // `yield` starts a statement and never an expression, as `x is` does above.
    [Fact]
    public void Yield_inside_brackets_closes_them() =>
        Assert.Equal(
            [
                IdentifierToken,
                IsKeyword,
                OpenParenToken,
                IntLiteralToken,
                CloseParenToken,
                NewLineToken,
                YieldKeyword,
                IdentifierToken,
                NewLineToken,
                EndOfFileToken,
            ],
            Kinds("x is (1\nyield x\n")
        );

    [Fact]
    public void A_keyword_deeper_than_its_brackets_is_left_to_the_parser() => Assert.Empty(Codes("f(\n    return\n)\n"));
}
