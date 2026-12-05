using Cartable.Syntax.Green;
using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax;

// The line width (spec 3.5): a line longer than the limit is broken where a rule says how, and only there. A list in
// brackets gets one element per line, a chain of calls or a pipeline one step per line, the outermost first; what no
// rule breaks stays, and is reported.
public sealed partial class Formatter
{
    // The lists and chains that a line may break at, each with how many others hold it and the tokens that start a line
    // when it breaks; and the chain of each step.
    sealed record Breaks(
        Dictionary<GreenNode, (int Depth, GreenToken[] Starts)> Points,
        Dictionary<GreenToken, GreenNode> ChainOf
    );

    readonly Breaks? breaks;

    // Where each list and chain step that the text writes on one line starts in the output, when `breaks` is known; and
    // where each comment that ends a line starts, which a line may pass the limit for without breaking.
    readonly List<(int Position, GreenNode Point)> candidates = [];
    readonly List<int> lineComments = [];
    int tokenStart; // where the text of the last token written starts in the output

    // Writes the tree, then, while lines are too long, breaks each of them at its outermost list or chain that starts
    // before the limit, as if the author had, and writes the tree again: what an author breaks, the next run of the
    // formatter keeps, so the text it gives formats to itself. A round that breaks nothing ends. Each round breaks one
    // level deeper, and a point past the limit never breaks, so the rounds are at most the limit over the indentation.
    static string WriteWithin(GreenNode root, FormatOptions options)
    {
        var broken = new HashSet<GreenToken>(ReferenceEqualityComparer.Instance);
        Breaks? breaks = null;
        while (true)
        {
            var formatter = new Formatter(root, options, broken, breaks);
            formatter.Write(root, None);
            var text = formatter.output.ToString().TrimEnd('\n');
            text = text.Length == 0 ? "" : text + "\n";
            if (options.MaxLineLength is not { } limit || formatter.LongLines(text, limit) is not { Count: > 0 } lines)
                return text;
            // The points are found once, when a line is too long, and the next round writes where they are.
            if (breaks is null)
                breaks = FindBreaks(root);
            else if (!formatter.Break(text, lines, limit, broken))
                return text;
        }
    }

    // The lines whose code, a comment at their end aside, is wider than the limit: where they start, and where their code
    // ends.
    List<(int Start, int End)> LongLines(string text, int limit)
    {
        var lines = new List<(int Start, int End)>();
        var comment = 0;
        for (var start = 0; start < text.Length; )
        {
            var end = text.IndexOf('\n', start);
            // A character takes two columns at most: a line half as long as the limit fits.
            if (2 * (end - start) > limit)
            {
                for (; comment < lineComments.Count && lineComments[comment] < start; comment++) { }
                var code = comment < lineComments.Count && lineComments[comment] < end ? lineComments[comment] : end;
                if (DisplayWidth.Of(text.AsSpan(start, code - start).TrimEnd(' ')) > limit)
                    lines.Add((start, code));
            }
            start = end + 1;
        }
        return lines;
    }

    // Breaks each line at the shallowest of its points that start before the limit, the first one among equals: the
    // outermost list or chain of the line. Whether a token was added to those that start a line.
    bool Break(string text, List<(int Start, int End)> lines, int limit, HashSet<GreenToken> broken)
    {
        var added = false;
        var next = 0;
        foreach (var (start, end) in lines)
        {
            for (; next < candidates.Count && candidates[next].Position < start; next++) { }
            (GreenNode Point, int Depth)? outermost = null;
            for (var i = next; i < candidates.Count && candidates[i].Position < end; i++)
            {
                var (position, point) = candidates[i];
                // A point past the limit leaves its line too long; so do those after it.
                if (DisplayWidth.Of(text.AsSpan(start, position - start)) >= limit)
                    break;
                var depth = breaks!.Points[point].Depth;
                if (outermost is not { } found || depth < found.Depth)
                    outermost = (point, depth);
            }
            if (outermost is { } chosen)
                foreach (var token in breaks!.Points[chosen.Point].Starts)
                    added |= broken.Add(token);
        }
        return added;
    }

    // The points of a tree. A list in brackets with an element breaks, as spec 3.4 joins its lines: a list of `<` only
    // inside a bracket that is not outside the block of a lambda around it. A pipeline breaks before each of its pipes, a
    // chain of two calls or more before the dot of each call, but not in the header of a block outside its brackets: its
    // last step would stand where the block starts. Nothing in a text breaks: its holes end on its lines.
    static Breaks FindBreaks(GreenNode root)
    {
        var breaks = new Breaks(new(ReferenceEqualityComparer.Instance), new(ReferenceEqualityComparer.Instance));
        // The nodes being read, each with its next slot, the points around it, whether a bracket holds it and whether it
        // is in the header of a block outside its brackets: on a stack, not in a recursion, as a long chain is a deep tree.
        var stack = new Stack<(GreenNode Node, int Slot, int Depth, bool InBracket, bool InHeader)>([
            (root, 0, 0, false, false),
        ]);
        while (stack.TryPop(out var top))
        {
            var (node, slot, depth, inBracket, inHeader) = top;
            if (slot == node.SlotCount)
                continue;
            stack.Push((node, slot + 1, depth, inBracket, inHeader));
            if (node.GetSlot(slot) is not GreenNode child || child.Kind == TextExpression)
                continue;
            var bracketed = InBrackets(node, slot);
            var header = IsHeader(node, slot) || inHeader && !bracketed;
            var starts =
                child.Kind == List ? ElementStarts(node, slot, inBracket)
                : header ? null
                : ChainSteps(node, slot, child);
            if (starts is not null)
            {
                breaks.Points[child] = (depth, starts);
                if (child.Kind != List)
                    foreach (var step in starts)
                        breaks.ChainOf[step] = child;
            }
            var lambdaBlock = node.Kind == LambdaExpression && child.Kind == Block;
            stack.Push((child, 0, starts is null ? depth : depth + 1, !lambdaBlock && (inBracket || bracketed), header));
        }
        return breaks;
    }

    // The expression of a block header that comes before its block (spec 3.2).
    static bool IsHeader(GreenNode node, int slot) =>
        (node.Kind, slot) switch
        {
            (IfStatement, IfStatementSyntax.ConditionSlot) => true,
            (ElseClause, ElseClauseSyntax.ConditionSlot) => true,
            (WhileStatement, WhileStatementSyntax.ConditionSlot) => true,
            (ForStatement, ForStatementSyntax.CollectionSlot) => true,
            (MatchExpression, MatchExpressionSyntax.ValueSlot) => true,
            (MatchGuard, MatchGuardSyntax.ConditionSlot) => true,
            (LockStatement, LockStatementSyntax.TargetsSlot) => true,
            _ => false,
        };

    // The first token of each element of the list at this slot, when it is a list in brackets that may break.
    static GreenToken[]? ElementStarts(GreenNode node, int slot, bool inBracket)
    {
        if (
            slot == 0
            || slot + 1 >= node.SlotCount
            || node.GetSlot(slot - 1) is not GreenToken open
            || !IsOpener(open, node.Kind)
            || node.GetSlot(slot + 1) is not GreenToken
            || open.Kind == LessThanToken && !inBracket
        )
            return null;
        var list = (GreenNode)node.GetSlot(slot)!;
        return [.. Enumerable.Range(0, (list.SlotCount + 1) / 2).Select(i => Tokens(Element(list, 2 * i)).First())];
    }

    // The steps of the chain whose last link is at this slot: the pipes of a pipeline, the dots of the calls of a chain
    // of two calls or more. Null for a link inside a chain, which its last link stands for.
    static GreenToken[]? ChainSteps(GreenNode parent, int slot, GreenNode child)
    {
        if (child.Kind == PipeExpression)
        {
            if (parent.Kind == PipeExpression && slot == 0)
                return null;
            var pipes = new List<GreenToken>();
            for (var link = child; link.Kind == PipeExpression; link = (GreenNode)link.GetSlot(0)!)
                pipes.Add((GreenToken)link.GetSlot(PipeExpressionSyntax.OperatorSlot)!);
            return [.. pipes];
        }
        if (!IsLink(child) || IsLink(parent) && slot == 0)
            return null;
        var calls = new List<GreenToken>();
        for (var link = child; IsLink(link); link = (GreenNode)link.GetSlot(0)!)
            if (link.Kind == CallExpression && link.GetSlot(0) is GreenNode { Kind: MemberAccessExpression } callee)
                calls.Add((GreenToken)callee.GetSlot(MemberAccessExpressionSyntax.DotSlot)!);
        return calls.Count >= 2 ? [.. calls] : null;
    }

    static bool IsLink(GreenNode node) => node.Kind is MemberAccessExpression or CallExpression or IndexExpression;

    // Whether the slot is between a bracket of the node and the bracket that closes it.
    static bool InBrackets(GreenNode node, int slot)
    {
        var open = 0;
        for (var i = 0; i < slot; i++)
            open += node.GetSlot(i) switch
            {
                GreenToken { Kind: OpenParenToken or OpenBracketToken or OpenBraceToken } => 1,
                GreenToken { Kind: CloseParenToken or CloseBracketToken or CloseBraceToken } => -1,
                _ => 0,
            };
        return open > 0;
    }
}
