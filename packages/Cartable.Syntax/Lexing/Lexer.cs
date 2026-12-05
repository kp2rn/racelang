using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Cartable.Syntax.Green;
using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax;

/// <summary>
/// Turns a source text into tokens and trivia (spec section 2). Every character ends up in exactly one token or
/// trivia, errors included, so the tokens' full text is always the source. Line breaks are trivia: the NEWLINE,
/// INDENT and DEDENT tokens of spec 3.3 are added afterwards, from the trivia.
/// </summary>
internal sealed partial class Lexer
{
    enum Mode
    {
        Hole,
        FormatSpec,
        Text,
        MultiLineText,
    }

    // An open text literal or hole. Start is where a text's content starts, or where a hole's "{" is. Depth counts
    // the brackets open inside a hole: only the hole's own "}" closes it, and only a ":" at its top starts a format.
    sealed class Frame(Mode mode, int start)
    {
        public Mode Mode = mode;
        public int Start => start;
        public int Depth;

        // A hole in single-line text ends with its line, so that a missing "}" does not swallow the next lines.
        public bool SingleLine;
    }

    readonly string text;
    readonly List<GreenToken> tokens = [];
    readonly List<Diagnostic> diagnostics = [];

    // The text literals and holes being lexed, innermost on top. Empty in plain code.
    readonly Stack<Frame> frames = new();
    int position;

    // The trivia of the token being lexed: one list for the whole file, as a builder for each token was most of what the
    // lexer allocated. Runs of spaces and a line feed, the trivia of most tokens, are shared objects.
    readonly List<GreenTrivia> trivia = [];
    static readonly GreenTrivia[] Spaces =
    [
        .. Enumerable.Range(0, 65).Select(count => new GreenTrivia(WhitespaceTrivia, new string(' ', count))),
    ];
    static readonly GreenTrivia LineFeed = new(EndOfLineTrivia, "\n");
    static readonly ImmutableArray<GreenTrivia> OneSpace = [Spaces[1]];
    static readonly ImmutableArray<GreenTrivia> OneLineFeed = [LineFeed];

    Lexer(string text) => this.text = text;

    public static (ImmutableArray<GreenToken> Tokens, ImmutableArray<Diagnostic> Diagnostics) Lex(string text)
    {
        var lexer = new Lexer(text);
        lexer.CheckCarriageReturns();
        lexer.LexAll();
        return ([.. lexer.tokens], [.. lexer.diagnostics]);
    }

    // Spec 1: a line ends with LF or CRLF. An editor may show a carriage return alone as a line break that Race does
    // not read, so that a comment would hide the code after it: it is refused anywhere, comments and text included.
    void CheckCarriageReturns()
    {
        for (var i = text.IndexOf('\r'); i >= 0; i = text.IndexOf('\r', i + 1))
        {
            if (i + 1 == text.Length || text[i + 1] != '\n')
                Report(DiagnosticCatalog.UnexpectedCharacter, i, 1, MessageId.LoneCarriageReturn);
        }
    }

    // Inside text and format specs, spaces and "//" are content, not trivia.
    bool InContent => frames.TryPeek(out var frame) && frame.Mode != Mode.Hole;

    bool InSingleLineHole => frames.TryPeek(out var frame) && frame.SingleLine;

    void LexAll()
    {
        while (true)
        {
            var leading = InContent ? [] : LexTrivia(trailing: false);
            if (position == text.Length && frames.Count == 0)
            {
                tokens.Add(new GreenToken(EndOfFileToken, "", leading, []));
                return;
            }
            var start = position;
            var kind = InContent ? LexContent() : LexCode();
            var tokenText = TokenText(kind, start);
            var trailing = InContent ? [] : LexTrivia(trailing: true);
            tokens.Add(new GreenToken(kind, tokenText, leading, trailing));
        }
    }

    // A keyword or a punctuation token shares the text of its kind; a name, a number or a text gets its own.
    string TokenText(SyntaxKind kind, int start)
    {
        var span = text.AsSpan(start, position - start);
        return SyntaxFacts.GetText(kind) is { } shared && span.SequenceEqual(shared) ? shared : span.ToString();
    }

    // Leading trivia runs up to the next token. Trailing trivia stops after the line break that ends the token's line.
    ImmutableArray<GreenTrivia> LexTrivia(bool trailing)
    {
        trivia.Clear();
        while (true)
        {
            var start = position;
            SyntaxKind kind;
            if (Peek() is ' ' or '\t')
            {
                while (Peek() is ' ' or '\t')
                    position++;
                kind = WhitespaceTrivia;
            }
            else if (At("//"))
            {
                kind =
                    At("//!") ? ModuleDocCommentTrivia
                    : At("///") && !At("////") ? DocCommentTrivia
                    : CommentTrivia;
                while (position < text.Length && !IsLineBreak())
                    position++;
                CheckTextDirection(start, MessageId.TextDirectionInComment);
            }
            else if (IsLineBreak() && !InSingleLineHole)
            {
                position += Peek() == '\r' ? 2 : 1;
                trivia.Add(position - start == 1 ? LineFeed : new GreenTrivia(EndOfLineTrivia, text[start..position]));
                if (trailing)
                    break;
                continue;
            }
            else
                break;
            var length = position - start;
            trivia.Add(
                kind == WhitespaceTrivia && length < Spaces.Length && !text.AsSpan(start, length).Contains('\t')
                    ? Spaces[length]
                    : new GreenTrivia(kind, text[start..position])
            );
        }
        return trivia switch
        {
            [] => [],
            [var only] when ReferenceEquals(only, Spaces[1]) => OneSpace,
            [var only] when ReferenceEquals(only, LineFeed) => OneLineFeed,
            _ => [.. trivia],
        };
    }

    SyntaxKind LexCode()
    {
        var hole = frames.TryPeek(out var frame) ? frame : null;
        if (hole is not null && (position == text.Length || hole.SingleLine && IsLineBreak()))
            return CloseUnclosedHole(hole);

        var c = Peek();
        if (char.IsLetter(c) || c == '_')
            return LexWord();
        if (char.IsAsciiDigit(c))
            return LexNumber();
        switch (c)
        {
            case '"':
                return LexOpeningQuote();
            case '\'':
                return LexChar();
            case '(' or '[' or '{':
                if (hole is not null)
                    hole.Depth++;
                position++;
                return c == '(' ? OpenParenToken
                    : c == '[' ? OpenBracketToken
                    : OpenBraceToken;
            case ')' or ']' or '}':
                position++;
                if (hole is { Depth: > 0 })
                    hole.Depth--;
                else if (hole is not null && c == '}')
                    frames.Pop();
                return c == ')' ? CloseParenToken
                    : c == ']' ? CloseBracketToken
                    : CloseBraceToken;
            case '/' when AtValueStart():
                return LexRegex();
            case ':' when hole is { Depth: 0 }:
                position++;
                hole.Mode = Mode.FormatSpec;
                return ColonToken;
            default:
                return LexPunctuation();
        }
    }

    SyntaxKind LexWord()
    {
        var start = position;
        while (char.IsLetterOrDigit(Peek()) || Peek() == '_')
            position++;
        var word = text.AsSpan(start, position - start);
        if (Ascii.IsValid(word))
            return SyntaxFacts.GetKeywordKind(word);
        Report(DiagnosticCatalog.InvalidName, start, word.Length, MessageId.NonAsciiName, ("word", word.ToString()));
        return IdentifierToken;
    }

    char Peek(int offset = 0) => position + offset < text.Length ? text[position + offset] : '\0';

    bool At(string expected) => text.AsSpan(position).StartsWith(expected, StringComparison.Ordinal);

    bool IsLineBreak() => Peek() == '\n' || Peek() == '\r' && Peek(1) == '\n';

    // Spec 2.1 and 2.4: a comment or a literal cannot hold a character that changes the direction of
    // the text; text holds it as an escape. Reported once per comment or literal, at its first such character.
    void CheckTextDirection(int start, MessageId message)
    {
        for (var i = start; i < position; i++)
        {
            if (!SyntaxFacts.IsTextDirectionCharacter(text[i]))
                continue;
            var code = ((int)text[i]).ToString("X4", CultureInfo.InvariantCulture);
            Report(DiagnosticCatalog.TextDirection, i, 1, message, ("character", $"U+{code}"), ("escape", $"\\u{{{code}}}"));
            return;
        }
    }

    void Report(
        DiagnosticDescriptor code,
        int start,
        int length,
        MessageId message,
        params ReadOnlySpan<MessageArgument> arguments
    ) => diagnostics.Add(new Diagnostic(code, message, [.. arguments], new TextSpan(start, length)));
}
