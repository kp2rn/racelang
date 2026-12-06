using System.Collections.Immutable;
using Cartable.Syntax.Green;
using Xunit;
using static Cartable.Syntax.SyntaxKind;
using static Cartable.Syntax.Tests.DiagnosticText;

namespace Cartable.Syntax.Tests;

public sealed class LexerTests
{
    // Every test also checks that the tokens give back their source exactly, errors or not.
    static (ImmutableArray<GreenToken> Tokens, ImmutableArray<Diagnostic> Diagnostics) Lex(string source)
    {
        var result = Lexer.Lex(source);
        Assert.Equal(source, string.Concat(result.Tokens.Select(token => token.ToFullString())));
        Assert.Equal(EndOfFileToken, result.Tokens[^1].Kind);
        return result;
    }

    static SyntaxKind[] Kinds(string source) => [.. Lex(source).Tokens.SkipLast(1).Select(token => token.Kind)];

    static string[] Codes(string source) => [.. Lex(source).Diagnostics.Select(diagnostic => diagnostic.Slug)];

    // Spec 2.3: the 58 keywords, the 19 built-in type names and the 4 words reserved for later phases.
    const string ReservedWords = """
        abstract and as assert atomic base break class cloneof const continue copyof else enum extends fail false fn for if
        implements in interface internal is lambda lazy lock match module mut none not or original override parallel
        partial pass private protected public readonly record return sealed self shared static struct true try type use
        virtual while xor yield
        int float decimal bool char text never i8 i16 i32 i64 i128 u8 u16 u32 u64 u128 f32 f64
        async await spawn unsafe
        """;

    [Fact]
    public void The_reserved_words_of_the_spec_are_the_keywords()
    {
        var words = ReservedWords.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(81, words.Length);
        Assert.All(words, word => Assert.EndsWith("Keyword", SyntaxFacts.GetKeywordKind(word).ToString()));
        Assert.Equal(
            words.Length,
            Enum.GetValues<SyntaxKind>().Count(kind => kind.ToString().EndsWith("Keyword", StringComparison.Ordinal))
        );
    }

    [Theory]
    [InlineData("python")]
    [InlineData("extend")]
    [InlineData("some")]
    [InlineData("ok")]
    [InlineData("err")]
    [InlineData("range")]
    [InlineData("_")]
    [InlineData("__race_main")]
    public void Contextual_keywords_and_other_names_are_identifiers(string word) =>
        Assert.Equal([IdentifierToken], Kinds(word));

    // `/` and `/=` divide only after a value: Regular_expressions checks them.
    [Fact]
    public void Operators_and_punctuation() =>
        Assert.Equal(
            [
                PlusToken,
                MinusToken,
                StarToken,
                PercentToken,
                StarStarToken,
                EqualsEqualsToken,
                BangEqualsToken,
                LessThanToken,
                LessThanEqualsToken,
                GreaterThanToken,
                GreaterThanEqualsToken,
                AmpersandToken,
                BarToken,
                CaretToken,
                TildeToken,
                LessThanLessThanToken,
                EqualsToken,
                PlusEqualsToken,
                MinusEqualsToken,
                StarEqualsToken,
                PercentEqualsToken,
                AmpersandEqualsToken,
                BarEqualsToken,
                CaretEqualsToken,
                LessThanLessThanEqualsToken,
                PipeToken,
                ParallelPipeToken,
                FanOutToken,
                ArrowToken,
                FatArrowToken,
                BangToken,
                QuestionToken,
                DotToken,
                CommaToken,
                ColonToken,
                OpenParenToken,
                CloseParenToken,
                OpenBracketToken,
                CloseBracketToken,
                OpenBraceToken,
                CloseBraceToken,
                AtToken,
            ],
            Kinds("+ - * % ** == != < <= > >= & | ^ ~ << = += -= *= %= &= |= ^= <<= |> ||> |*> -> => ! ? . , : ( ) [ ] { } @")
        );

    [Fact]
    public void Shift_right_stays_two_tokens_for_the_parser()
    {
        Assert.Equal([IdentifierToken, GreaterThanToken, GreaterThanToken, IntLiteralToken], Kinds("x >> 8"));
        Assert.Equal([IdentifierToken, GreaterThanToken, GreaterThanEqualsToken, IntLiteralToken], Kinds("x >>= 1"));
    }

    [Theory]
    [InlineData("42", IntLiteralToken)]
    [InlineData("1_000_000", IntLiteralToken)]
    [InlineData("0xFF", IntLiteralToken)]
    [InlineData("0x2545_F491", IntLiteralToken)]
    [InlineData("0b1010", IntLiteralToken)]
    [InlineData("0o755", IntLiteralToken)]
    [InlineData("3.14", FloatLiteralToken)]
    [InlineData("1e-9", FloatLiteralToken)]
    [InlineData("6.02e23", FloatLiteralToken)]
    [InlineData("1E5", FloatLiteralToken)]
    [InlineData("250_000.0", FloatLiteralToken)]
    public void Numbers(string source, SyntaxKind kind)
    {
        var (tokens, diagnostics) = Lex(source);
        Assert.Empty(diagnostics);
        Assert.Equal(kind, tokens[0].Kind);
        Assert.Equal(source, tokens[0].Text);
    }

    [Fact]
    public void A_method_call_on_an_integer_is_not_a_float() =>
        Assert.Equal([IntLiteralToken, DotToken, IdentifierToken], Kinds("1.max"));

    [Theory]
    [InlineData("1.", "invalid-number")]
    [InlineData("1__000", "invalid-number")]
    [InlineData("1_", "invalid-number")]
    [InlineData("0x", "invalid-number")]
    [InlineData("0b102", "invalid-number")]
    [InlineData("0o789", "invalid-number")]
    [InlineData("0x_FF", "invalid-number")]
    [InlineData("10u8", "invalid-number")]
    [InlineData("1.5f", "invalid-number")]
    public void Invalid_numbers(string source, string code) => Assert.Equal([code], Codes(source));

    [Theory]
    [InlineData("'a'")]
    [InlineData("'é'")]
    [InlineData("'\\n'")]
    [InlineData("'\\0'")]
    [InlineData("'\\''")]
    [InlineData("'\\u{20AC}'")]
    public void Chars(string source)
    {
        var (tokens, diagnostics) = Lex(source);
        Assert.Empty(diagnostics);
        Assert.Equal([CharLiteralToken, EndOfFileToken], tokens.Select(token => token.Kind));
    }

    [Theory]
    [InlineData("''", "invalid-text")]
    [InlineData("'ab'", "invalid-text")]
    [InlineData("'a", "invalid-text")]
    [InlineData("'\\q'", "invalid-text")]
    public void Invalid_chars(string source, string code) => Assert.Equal([code], Codes(source));

    [Fact]
    public void Text_is_split_around_its_holes() =>
        Assert.Equal(
            [
                StringStartToken,
                StringTextToken,
                OpenBraceToken,
                IdentifierToken,
                CloseBraceToken,
                StringTextToken,
                StringEndToken,
            ],
            Kinds("\"Hello, {name}!\"")
        );

    [Fact]
    public void A_colon_at_the_top_of_a_hole_starts_its_format() =>
        Assert.Equal(
            [
                StringStartToken,
                OpenBraceToken,
                IdentifierToken,
                DotToken,
                IdentifierToken,
                ColonToken,
                FormatSpecToken,
                CloseBraceToken,
                StringEndToken,
            ],
            Kinds("\"{row.balance:>12.2}\"")
        );

    [Fact]
    public void A_colon_inside_brackets_is_a_slice() =>
        Assert.Equal(
            [
                StringStartToken,
                OpenBraceToken,
                IdentifierToken,
                OpenBracketToken,
                IntLiteralToken,
                ColonToken,
                IntLiteralToken,
                CloseBracketToken,
                CloseBraceToken,
                StringEndToken,
            ],
            Kinds("\"{xs[1:3]}\"")
        );

    [Fact]
    public void A_hole_can_hold_text() =>
        Assert.Equal(
            [
                StringStartToken,
                OpenBraceToken,
                IdentifierToken,
                PipeToken,
                IdentifierToken,
                OpenParenToken,
                StringStartToken,
                StringTextToken,
                StringEndToken,
                CloseParenToken,
                CloseBraceToken,
                StringEndToken,
            ],
            Kinds("\"{names |> join(\", \")}\"")
        );

    [Fact]
    public void Doubled_braces_and_escapes_are_text()
    {
        var (tokens, diagnostics) = Lex("\"{{x}} \\n \\\" \\u{20AC} // not a comment\"");
        Assert.Empty(diagnostics);
        Assert.Equal([StringStartToken, StringTextToken, StringEndToken, EndOfFileToken], tokens.Select(t => t.Kind));
    }

    [Fact]
    public void Multi_line_text()
    {
        var (tokens, diagnostics) = Lex("return \"\"\"\n    # {title}\n\n    | a:1 |\n    \"\"\"\n");
        Assert.Empty(diagnostics);
        Assert.Equal(
            [
                ReturnKeyword,
                StringStartToken,
                StringTextToken,
                OpenBraceToken,
                IdentifierToken,
                CloseBraceToken,
                StringTextToken,
                StringEndToken,
                EndOfFileToken,
            ],
            tokens.Select(token => token.Kind)
        );
    }

    // A line of a multi-line text less indented than its closing `"""` points at that `"""`, which sets the margin.
    [Fact]
    public void A_line_under_the_margin_of_a_text_points_at_its_closing_quotes()
    {
        const string source = "return \"\"\"\n  a\n    \"\"\"\n";
        var diagnostic = Assert.Single(Lex(source).Diagnostics);
        Assert.Equal(MessageId.MultilineTextIndentation, diagnostic.Message);
        Assert.Equal(new TextSpan(source.LastIndexOf("\"\"\"", StringComparison.Ordinal), 3), diagnostic.Related);
    }

    [Theory]
    [InlineData("\"abc", "invalid-text")]
    [InlineData("\"a } b\"", "invalid-text")]
    [InlineData("\"\\q\"", "invalid-text")]
    [InlineData("\"\\{\"", "invalid-text")]
    [InlineData("\"\\u{110000}\"", "invalid-text")]
    [InlineData("\"\\u{D800}\"", "invalid-text")]
    [InlineData("\"\\u{DFFF}\"", "invalid-text")]
    [InlineData("\"{x:.}\"", "invalid-text")]
    [InlineData("\"{x:.2f}\"", "invalid-text")]
    [InlineData("\"{x\"", "invalid-text invalid-text invalid-text")]
    [InlineData("\"\"\"abc\n\"\"\"", "invalid-text")]
    [InlineData("\"\"\"\n    abc\"\"\"", "invalid-text")]
    [InlineData("\"\"\"\n  abc\n    \"\"\"", "invalid-text")]
    [InlineData("\"\"\"\nabc", "invalid-text")]
    public void Invalid_text(string source, string codes) => Assert.Equal(codes.Split(' '), Codes(source));

    // A `/` where a value is expected starts a regular expression; after a value, it divides.
    [Theory]
    [InlineData("x is /\\d+/i", "IdentifierToken IsKeyword RegexLiteralToken")]
    [InlineData("x / 2 / y", "IdentifierToken SlashToken IntLiteralToken SlashToken IdentifierToken")]
    [InlineData(
        "(a) / b[0] / 2",
        "OpenParenToken IdentifierToken CloseParenToken SlashToken IdentifierToken OpenBracketToken IntLiteralToken CloseBracketToken SlashToken IntLiteralToken"
    )]
    [InlineData("split(/[/,]\\s*/)", "IdentifierToken OpenParenToken RegexLiteralToken CloseParenToken")]
    [InlineData(
        "/a\\/b/.matches(s)",
        "RegexLiteralToken DotToken IdentifierToken OpenParenToken IdentifierToken CloseParenToken"
    )]
    [InlineData("x /= 2", "IdentifierToken SlashEqualsToken IntLiteralToken")]
    [InlineData("n as float / 2", "IdentifierToken AsKeyword FloatKeyword SlashToken IntLiteralToken")]
    [InlineData("self / 2", "SelfKeyword SlashToken IntLiteralToken")]
    [InlineData("\"{/a/}\"", "StringStartToken OpenBraceToken RegexLiteralToken CloseBraceToken StringEndToken")]
    public void Regular_expressions(string source, string kinds) =>
        Assert.Equal(kinds.Split(' ').Select(Enum.Parse<SyntaxKind>), Kinds(source));

    [Theory]
    [InlineData("x is /\\d+", "invalid-regex")]
    [InlineData("x is /a/g", "invalid-regex")]
    [InlineData("x is /a/imsxy", "invalid-regex")]
    [InlineData("x is /a/ii", "invalid-regex")]
    [InlineData("x is /a\u202E/", "text-direction")]
    public void Invalid_regular_expressions(string source, string code) => Assert.Equal([code], Codes(source));

    [Fact]
    public void A_Python_format_gets_its_Race_spelling() =>
        Assert.Contains("write `.2`", Said(Lex("\"{x:.2f}\"").Diagnostics.Single()));

    // The help of a token in error writes Race that means the same: braces of a text doubled, never a hole, and no `_`
    // left at the end of digits.
    [Theory]
    [InlineData("'{}'", "write `\"{{}}\"` for text")]
    [InlineData("'{x}'", "write `\"{{x}}\"` for text")]
    [InlineData("10_u8", "write `10 as u8`")]
    [InlineData("1_.", "write `1.0`")]
    public void The_help_of_a_token_writes_the_same_in_Race(string source, string help) =>
        Assert.Contains(help, Said(Lex(source).Diagnostics.Single()));

    // A docstring becomes the comment of its place: `//!` at the top of the file, `///` above a type or a function.
    [Theory]
    [InlineData("\"\"\"The shop.\"\"\"\n", "write `//! The shop.` at the top of the file")]
    [InlineData("\n\n  \"\"\"The shop.\"\"\"\n", "write `//! The shop.` at the top of the file")]
    [InlineData("public class Shop:\n\n    \"\"\"A shop.\"\"\"\n", "write `/// A shop.` above the type")]
    [InlineData("def total(xs):\n    \"\"\"The total.\"\"\"\n", "write `/// The total.` above the function")]
    public void A_docstring_becomes_the_comment_of_its_place(string source, string help) =>
        Assert.Contains(help, Said(Lex(source).Diagnostics[0]));

    [Fact]
    public void Unterminated_text_ends_with_its_line()
    {
        Assert.Equal(
            [
                IdentifierToken,
                OpenParenToken,
                StringStartToken,
                StringTextToken,
                StringEndToken,
                IdentifierToken,
                IsKeyword,
                IntLiteralToken,
            ],
            Kinds("print(\"abc)\nx is 1\n")
        );
        Assert.Equal(["invalid-text"], Codes("print(\"abc)\nx is 1\n"));
    }

    [Fact]
    public void An_unclosed_hole_in_single_line_text_ends_with_its_line()
    {
        Assert.Equal(["invalid-text", "invalid-text"], Codes("print(\"{x)\nmut y is 1\n"));
        Assert.Contains(MutKeyword, Kinds("print(\"{x)\nmut y is 1\n"));
    }

    [Fact]
    public void Comments_and_line_breaks_are_trivia()
    {
        var (tokens, _) = Lex("//! Module.\n\n/// Item.\nx  // note\ny\r\n//// plain\n");
        Assert.Equal(
            [ModuleDocCommentTrivia, EndOfLineTrivia, EndOfLineTrivia, DocCommentTrivia, EndOfLineTrivia],
            tokens[0].LeadingTrivia.Select(trivia => trivia.Kind)
        );
        Assert.Equal(
            [WhitespaceTrivia, CommentTrivia, EndOfLineTrivia],
            tokens[0].TrailingTrivia.Select(trivia => trivia.Kind)
        );
        Assert.Equal("\r\n", tokens[1].TrailingTrivia.Single().Text);
        Assert.Equal([CommentTrivia, EndOfLineTrivia], tokens[2].LeadingTrivia.Select(trivia => trivia.Kind));
    }

    [Theory]
    [InlineData(";")]
    [InlineData("\\")]
    [InlineData("#")]
    [InlineData("$")]
    [InlineData("\r")]
    [InlineData("😀")]
    public void Unexpected_characters(string source)
    {
        Assert.Equal([BadToken], Kinds(source));
        Assert.Equal(["unexpected-character"], Codes(source));
    }

    // An editor may show a carriage return alone as a line break, which Race does not read: in a comment, the code
    // after it would be comment text. So it is refused anywhere, once.
    [Theory]
    [InlineData("x is 1 // note\rprivate const Y is 2\n", 14)]
    [InlineData("x is \"a\rb\"\n", 7)]
    [InlineData("x is \"\"\"\n    a\r    b\n    \"\"\"\n", 14)]
    [InlineData("x is 1\r", 6)]
    public void A_carriage_return_alone_is_refused_anywhere(string source, int at)
    {
        var diagnostic = Assert.Single(Lex(source).Diagnostics);
        Assert.Equal("unexpected-character", diagnostic.Slug);
        Assert.Equal(new TextSpan(at, 1), diagnostic.Span);
        Assert.StartsWith("a carriage return alone", diagnostic.GetMessage(), StringComparison.Ordinal);
    }

    [Fact]
    public void Names_are_ascii() => Assert.Equal(["invalid-name"], Codes("café"));

    // Trojan Source: once per comment or literal, at its first such character; text takes an escape.
    [Theory]
    [InlineData("x is 1 // \u202Eadmin\u202C\n", 10)]
    [InlineData("/// \u2066doc\u2069\n", 4)]
    [InlineData("x is \"user\u202E \u2066admin\"\n", 10)]
    [InlineData("x is \"\"\"\n    \u202Bline\n    \"\"\"\n", 13)]
    [InlineData("x is '\u202D'\n", 6)]
    [InlineData("x is 1 // a \u2069 alone\n", 12)]
    public void Text_direction_characters_are_refused_in_comments_and_text(string source, int at)
    {
        var diagnostic = Assert.Single(Lex(source).Diagnostics);
        Assert.Equal("text-direction", diagnostic.Slug);
        Assert.Equal(new TextSpan(at, 1), diagnostic.Span);
    }

    [Fact]
    public void A_text_direction_character_is_named_and_its_escape_is_fine()
    {
        Assert.Contains("write its escape `\\u{202E}`", Said(Lex("\"a\u202Eb\"").Diagnostics.Single()));
        Assert.Empty(Lex("\"a\\u{202E}b\"").Diagnostics);
        Assert.Equal("U+202E starts no name, number, operator or text", Lex("\u202E").Diagnostics.Single().GetMessage());
    }

    // Broken input must still end, and give back its source (checked by Lex).
    [Theory]
    [InlineData("\"")]
    [InlineData("\"{")]
    [InlineData("\"{\"")]
    [InlineData("\"{x:")]
    [InlineData("\"\"\"")]
    [InlineData("\"\"\"\n{")]
    [InlineData("'")]
    [InlineData("'\\")]
    [InlineData("\"\\u{")]
    [InlineData("0x_")]
    [InlineData("a\rb")]
    [InlineData("}}}")]
    public void Broken_sources_still_give_back_their_text(string source) => Lex(source);
}
