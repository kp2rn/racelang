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

    // Where each list and chain step that the text writes on one line starts in the output, when `breaks` is known, and
    // where each of those lists opens and closes; and where each comment that ends a line starts, which a line may pass
    // the limit for without breaking.
    readonly List<(int Position, GreenNode Point)> candidates = [];
    readonly Dictionary<GreenNode, (int Open, int Close)> listSpans = new(ReferenceEqualityComparer.Instance);
    readonly List<int> lineComments = [];
    int tokenStart; // where the text of the last token written starts in the output

    // Writes the tree, then, while lines are too long, breaks each of them at its outermost list or chain that starts
    // before the limit, as if the author had, and writes the tree again: what an author breaks, the next run of the
    // formatter keeps, so the text it gives formats to itself. A round that breaks nothing ends. A round breaks every
    // line one level deeper, the points side by side at once, and a point past the limit never breaks: the rounds are
    // about the limit over the indentation at most.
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
                var line = text.AsSpan(
                    start,
                    (comment < lineComments.Count ? Math.Min(lineComments[comment], end) : end) - start
                );
                var code = line.TrimEnd(' ');
                if (DisplayWidth.Of(code) > limit)
                    lines.Add((start, start + code.Length));
            }
            start = end + 1;
        }
        return lines;
    }

    // Breaks each line at the shallowest of its points that start before the limit: the outermost list or chain of the
    // line, whose start then fits. Of points side by side, a list after which the rest of the line fits comes first, the
    // one that holds the most, the last of equals: one break makes the line fit, and frees the most. When none does, the
    // last breaks, which keeps the most on the first line. A list of one element breaks in vain when that element is
    // still too wide on a line of its own and holds no point: it does not count. When the point is a list that opens and
    // closes on the line, what follows it is a line of its own in the next round, at the indentation of this one: while
    // that is still too wide, it breaks here as the next round would, so that points side by side take one round, not one
    // each. Whether a token was added to those that start a line.
    bool Break(string text, List<(int Start, int End)> lines, int limit, HashSet<GreenToken> broken)
    {
        var added = false;
        var next = 0;
        foreach (var (start, end) in lines)
        {
            for (; next < candidates.Count && candidates[next].Position < start; next++) { }
            var line = text.AsSpan(start, end - start);
            var columns = Columns(line);
            var indent = line.Length - line.TrimStart(' ').Length;
            // Where a list that opens at this place closes, when it closes on the line.
            int? CloseOf(int i) =>
                listSpans.TryGetValue(candidates[i].Point, out var span)
                && span.Open == candidates[i].Position
                && span.Close < end
                    ? span.Close
                    : null;
            // The rest of the line that still breaks: from `from`, after `lead` columns; its points from `first`.
            var (first, from, lead) = (next, start, 0);
            while (true)
            {
                (int Index, int Depth, bool Fits, int Held)? outermost = null;
                for (var i = first; i < candidates.Count && candidates[i].Position < end; i++)
                {
                    var (place, candidate) = candidates[i];
                    // A point past the limit leaves its line too long; so do those after it.
                    if (lead + columns[place - start] - columns[from - start] >= limit)
                        break;
                    // A list stands at its bracket, and again at each comma: its first place on the line counts.
                    if (outermost is { } found && candidates[found.Index].Point == candidate)
                        continue;
                    var depth = breaks!.Points[candidate].Depth;
                    var close = CloseOf(i);
                    var held = close is { } at ? columns[at - start] - columns[place + 1 - start] : 0;
                    var inVain =
                        close is { } last
                        && breaks.Points[candidate].Starts.Length == 1
                        && (i + 1 == candidates.Count || candidates[i + 1].Position >= last)
                        && indent + indentWidth + held + 1 > limit;
                    if (inVain)
                        continue;
                    var fits = close is { } rest && indent + columns[end - start] - columns[rest - start] <= limit;
                    if (
                        outermost is not { } best
                        || depth < best.Depth
                        || depth == best.Depth && (fits && !best.Fits || fits == best.Fits && (!fits || held >= best.Held))
                    )
                        outermost = (i, depth, fits, held);
                }
                if (outermost is not { } chosen)
                    break;
                var (position, point) = candidates[chosen.Index];
                foreach (var token in breaks!.Points[point].Starts)
                    added |= broken.Add(token);
                if (!listSpans.TryGetValue(point, out var span) || span.Open != position || span.Close >= end)
                    break;
                (from, lead) = (span.Close, indent);
                if (lead + columns[end - start] - columns[from - start] <= limit)
                    break;
                for (first = chosen.Index; first < candidates.Count && candidates[first].Position <= span.Close; first++) { }
            }
        }
        return added;
    }

    // The columns on screen before each character of a line, and after its last one.
    static int[] Columns(ReadOnlySpan<char> line)
    {
        var columns = new int[line.Length + 1];
        var (at, width) = (0, 0);
        foreach (var rune in line.EnumerateRunes())
        {
            columns[at] = width;
            if (rune.Utf16SequenceLength == 2)
                columns[at + 1] = width;
            at += rune.Utf16SequenceLength;
            width += DisplayWidth.Of(rune);
        }
        columns[at] = width;
        return columns;
    }

    // The points of a tree. A list in brackets with an element breaks, as spec 3.4 joins its lines: a list of `<` only
    // inside a bracket that is not outside the block of a lambda around it. A pipeline breaks before each of its pipes, a
    // chain of two calls or more before the dot of each call, but not in the header of a block, whose last line would
    // then stand where the block starts, and not as an operand, of a sign or `not` too, or in parentheses or after `try`
    // that are one: the steps of two chains side by side would line up as one, and the first line of a chain after a
    // sign would read as all it applies to. Nothing in a text breaks: its holes end on its lines.
    static Breaks FindBreaks(GreenNode root)
    {
        var breaks = new Breaks(new(ReferenceEqualityComparer.Instance), new(ReferenceEqualityComparer.Instance));
        // The nodes being read, each with its next slot, the points around it, whether a bracket holds it, whether it is
        // in the header of a block and whether it is an operand: on a stack, not in a recursion, as a long chain is a
        // deep tree.
        var stack = new Stack<(GreenNode Node, int Slot, int Depth, bool InBracket, bool InHeader, bool Operand)>([
            (root, 0, 0, false, false, false),
        ]);
        while (stack.TryPop(out var top))
        {
            var (node, slot, depth, inBracket, inHeader, operand) = top;
            if (slot == node.SlotCount)
                continue;
            stack.Push((node, slot + 1, depth, inBracket, inHeader, operand));
            if (node.GetSlot(slot) is not GreenNode child || child.Kind == TextExpression)
                continue;
            // The block of a lambda is lines of their own, outside the brackets and the header around it.
            var lambdaBlock = node.Kind == LambdaExpression && child.Kind == Block;
            var header = !lambdaBlock && (inHeader || IsHeader(node, slot));
            var isOperand =
                node.Kind is BinaryExpression or IsExpression or CastExpression or ConditionalExpression or UnaryExpression
                || operand && node.Kind is ParenthesizedExpression or TryExpression;
            var starts =
                child.Kind == List ? ElementStarts(node, slot, inBracket)
                : header || isOperand ? null
                : ChainSteps(node, slot, child);
            if (starts is not null)
            {
                breaks.Points[child] = (depth, starts);
                if (child.Kind != List)
                    foreach (var step in starts)
                        breaks.ChainOf[step] = child;
            }
            var inBrackets = !lambdaBlock && (inBracket || InBrackets(node, slot));
            stack.Push((child, 0, starts is null ? depth : depth + 1, inBrackets, header, isOperand));
        }
        return breaks;
    }

    // The expression of a block header that comes before its block (spec 3.2), and the value of a property whose
    // accessors come below it.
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
            (FieldDeclaration, FieldDeclarationSyntax.DefaultSlot) => node.GetSlot(FieldDeclarationSyntax.AccessorsSlot)
                is not null,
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
