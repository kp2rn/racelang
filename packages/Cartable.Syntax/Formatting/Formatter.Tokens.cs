using Cartable.Syntax.Green;
using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax;

// Tokens, line breaks, comments and blank lines.
public sealed partial class Formatter
{
    void WriteToken(GreenToken token, Role role)
    {
        switch (token.Kind)
        {
            case NewLineToken:
                EndLine();
                return;
            case IndentToken:
                level++;
                blockColumns.Push(-1);
                return;
            case DedentToken:
                var column = blockColumns.TryPop(out var known) && known >= 0 ? known : int.MaxValue;
                endedBlocks.Add((column, level));
                level--;
                return;
            case EndOfFileToken:
                EndLine();
                nextBlankLines = BlankLines.Keep;
                pendingIndent = 0;
                WriteLeadingTrivia(token, 0);
                return;
        }

        if (!atLineStart && (mustBreak || HasComment(token) || lineStarts.Contains(token)))
            BreakLine(KeptBreakIndent(token, role));
        var startsLine = atLineStart;
        if (atLineStart)
        {
            var indent = role == Role.Close && brackets.Count > 0 ? brackets.Peek().Base : pendingIndent ?? level;
            WriteLeadingTrivia(token, indent);
            output.Append(' ', indent * indentWidth);
            lineIndent = indent;
            if (!IsChainToken(token.Kind))
                anchor = indent;
            atLineStart = false;
            pendingIndent = null;
        }
        else if (Spaced(previous, role) || BracesTouch(token, role))
            output.Append(' ');
        tokenStart = output.Length;
        // The lines of a multi-line text end with LF, as the others: CRLF is read as LF (spec 1).
        output.Append(token.Kind == StringTextToken ? token.Text.Replace("\r\n", "\n", StringComparison.Ordinal) : token.Text);
        previous = role;
        if (!startsLine && breaks is not null && breaks.ChainOf.TryGetValue(token, out var chain))
            candidates.Add((tokenStart, chain));
        endedBlocks.Clear();
        if (blockColumns.TryPeek(out var blockColumn) && blockColumn < 0)
        {
            blockColumns.Pop();
            blockColumns.Push(token.LeadingTrivia is [.., { Kind: WhitespaceTrivia } spaces] ? spaces.Text.Length : 0);
        }

        // Lines inside a bracket are indented from the line of the bracket.
        if (role is Role.Open or Role.AttachedOpen)
            brackets.Push((lineIndent, anchor));
        else if (role == Role.Close && brackets.Count > 0)
            anchor = brackets.Pop().Anchor;

        // A comment after the token ends the line, with the author's spaces before it.
        var comment = token.TrailingTrivia.FirstOrDefault(trivia =>
            trivia.Kind is CommentTrivia or DocCommentTrivia or ModuleDocCommentTrivia
        );
        if (comment is not null)
        {
            commentAt = output.Length;
            lineComments.Add(commentAt);
            var space = token.TrailingTrivia.TakeWhile(trivia => trivia != comment).LastOrDefault();
            output.Append(space is { Kind: WhitespaceTrivia } ? space.Text.Replace('\t', ' ') : " ");
            output.Append(comment.Text.TrimEnd());
            mustBreak = true;
        }
    }

    // In a hole, `{{` and `}}` would be braces of the text: a map at the start or at the end of a hole keeps a space.
    bool BracesTouch(GreenToken token, Role role) =>
        token.Kind == OpenBraceToken && role == Role.Open && previous == Role.TextInner
        || token.Kind == CloseBraceToken && role == Role.TextInner && previous == Role.Close && output[^1] == '}';

    // A line break the author wrote inside a bracket or before a chain line: a closing bracket goes back to the
    // bracket's line, a chain line one level deeper than its expression, any other line one level inside the bracket.
    int KeptBreakIndent(GreenToken token, Role role) =>
        role == Role.Close && brackets.Count > 0 ? brackets.Peek().Base
        : IsChainToken(token.Kind) || brackets.Count == 0 ? anchor + 1
        : brackets.Peek().Base + 1;

    void BreakLine(int indent)
    {
        EndLine();
        pendingIndent = indent;
    }

    void EndLine()
    {
        if (!atLineStart)
            output.Append('\n');
        atLineStart = true;
        mustBreak = false;
        previous = Role.Layout;
    }

    // The comment lines and blank lines before a token that starts a line. A comment at least as deep as a block that
    // ended before the token stays in that block, with the author's blank line above it, and so does one deeper than the
    // closing bracket of a list over several lines, with its elements; a doc comment, and any comment below one that does
    // not stay, goes with the token, whose blank lines go before the first of them.
    void WriteLeadingTrivia(GreenToken token, int indent)
    {
        var policy = nextBlankLines;
        nextBlankLines = BlankLines.Keep;
        var blank = 0;
        var lineHasComment = false;
        var first = true;
        var afterModuleDoc = false;
        var run = new List<GreenTrivia>();
        var (runLevel, column, deepest) = (indent, 0, int.MaxValue);
        var own = token.LeadingTrivia is [.., { Kind: WhitespaceTrivia } spaces] ? spaces.Text.Length : 0;

        foreach (var trivia in token.LeadingTrivia.Append(null))
        {
            var isComment = trivia?.Kind is CommentTrivia or DocCommentTrivia or ModuleDocCommentTrivia;
            var commentLevel = indent;
            if (isComment)
            {
                // The innermost block the comment is as deep as, or else the list it is deeper than the bracket of; it
                // goes no deeper than the comment above it.
                var inside = -1;
                if (trivia!.Kind == CommentTrivia)
                {
                    foreach (var ended in endedBlocks)
                        if (ended.Column <= column)
                        {
                            inside = ended.Level;
                            break;
                        }
                    if (inside < 0 && elementLevel is { } elements && column > own)
                        inside = elements;
                }
                if (inside >= 0)
                    commentLevel = Math.Max(indent, Math.Min(inside, deepest));
                deepest = commentLevel;
            }
            // A run of doc lines ends at a blank line, another kind of comment or level, or the token.
            if (
                run.Count > 0
                && (trivia is null || blank > 0 || isComment && (trivia.Kind != run[0].Kind || commentLevel != runLevel))
            )
            {
                foreach (var line in run[0].Kind == CommentTrivia ? run.Select(t => t.Text) : AlignTags(run))
                    output.Append(' ', runLevel * indentWidth).Append(line.TrimEnd()).Append('\n');
                afterModuleDoc = run[0].Kind == ModuleDocCommentTrivia;
                run.Clear();
            }
            if (trivia is null)
                break;
            if (trivia.Kind == WhitespaceTrivia)
                column = trivia.Text.Length;
            else if (trivia.Kind == EndOfLineTrivia)
            {
                if (!lineHasComment)
                    blank++;
                lineHasComment = false;
                column = 0;
            }
            else if (isComment)
            {
                if (run.Count == 0)
                {
                    var stays = commentLevel > indent;
                    output.Append('\n', BlankLinesFor(first && !stays ? policy : BlankLines.Keep, blank));
                    first &= stays;
                    blank = 0;
                    runLevel = commentLevel;
                }
                run.Add(trivia);
                lineHasComment = true;
            }
        }
        // The module comment is a group of its own: one blank line after it.
        var last =
            first ? policy
            : afterModuleDoc ? BlankLines.One
            : BlankLines.Keep;
        output.Append('\n', BlankLinesFor(last, blank));
    }

    static int BlankLinesFor(BlankLines policy, int source) =>
        policy switch
        {
            BlankLines.None => 0,
            BlankLines.One => 1,
            _ => Math.Min(source, 1),
        };
}
