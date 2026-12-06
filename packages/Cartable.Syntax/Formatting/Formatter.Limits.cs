using System.Collections.Immutable;
using System.Globalization;
using Cartable.Syntax.Green;
using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax;

// The limits of FormatOptions that a formatted text goes over, as warnings in the order of the text.
public sealed partial class Formatter
{
    static ImmutableArray<Diagnostic> Findings(SyntaxTree formatted, FormatOptions options)
    {
        var findings = new List<Diagnostic>();
        if (options.MaxLineLength is { } limit)
            FindLongLines(formatted.Text, limit, findings);
        if (options.MaxParameters is not null || options.MaxNesting is not null)
            FindInTree(formatted.Root.Green, options, findings);
        return [.. findings.OrderBy(finding => finding.Span.Start)];
    }

    // A number of a message, in digits in every language, as the depth of nesting-too-deep.
    static MessageArgument Number(string name, int value) => (name, value.ToString(CultureInfo.InvariantCulture));

    // Each line wider than the limit, from its first column past the limit to its end.
    static void FindLongLines(string text, int limit, List<Diagnostic> findings)
    {
        for (var start = 0; start < text.Length; )
        {
            var end = text.IndexOf('\n', start);
            var line = text.AsSpan(start, end - start);
            if (2 * line.Length > limit && DisplayWidth.Of(line) is var width && width > limit)
            {
                var (columns, past) = (0, 0);
                foreach (var rune in line.EnumerateRunes())
                {
                    columns += DisplayWidth.Of(rune);
                    if (columns > limit)
                        break;
                    past += rune.Utf16SequenceLength;
                }
                findings.Add(
                    new(
                        DiagnosticCatalog.LineTooLong,
                        MessageId.LineTooLong,
                        [Number("width", width), Number("limit", limit)],
                        new(start + past, line.Length - past)
                    )
                );
            }
            start = end + 1;
        }
    }

    // A function or an `init` with too many parameters, at its name; a block nested too deep inside its function, at its
    // header, the first of a run too deep only. Each block inside a function counts one level, as its indentation does:
    // that of an `if`, `else`, `for`, `while`, `parallel`, `lock`, lambda or arm, and the arms of a `match`.
    static void FindInTree(GreenNode root, FormatOptions options, List<Diagnostic> findings)
    {
        // The elements being read, each with where it starts in the text and the blocks around it: on a stack, not in a
        // recursion, as a long chain is a deep tree.
        var stack = new Stack<(GreenNode Node, int Position, int Depth)>([(root, 0, 0)]);
        while (stack.TryPop(out var top))
        {
            var (node, position, depth) = top;
            if (options.MaxParameters is { } most && ParametersOf(node) is var (count, name) && count > most)
                findings.Add(
                    new(
                        DiagnosticCatalog.TooManyParameters,
                        MessageId.TooManyParameters,
                        [("name", ((GreenToken)node.GetSlot(name)!).Text), Number("count", count), Number("limit", most)],
                        SpanOf(node, position, name)
                    )
                );
            var at = position;
            for (var i = 0; i < node.SlotCount; i++)
            {
                if (node.GetSlot(i) is not { } slot)
                    continue;
                if (slot is GreenNode child)
                {
                    var nested =
                        child.Kind == MatchExpression
                        || child.Kind == Block
                            && node.Kind is not (FunctionDeclaration or InitDeclaration or AccessorDeclaration);
                    var inner = nested ? depth + 1 : depth;
                    if (nested && inner - 1 == options.MaxNesting)
                    {
                        // The header of a block is the line of its node; that of the arms of a `match`, the `match`.
                        var (header, from) = child.Kind == MatchExpression ? (child, at) : (node, position);
                        var first = Tokens(header).First();
                        findings.Add(
                            new(
                                DiagnosticCatalog.TooManyNestedBlocks,
                                MessageId.TooManyNestedBlocks,
                                [Number("depth", inner), Number("limit", inner - 1)],
                                new(from + first.LeadingWidth, first.Text.Length)
                            )
                        );
                    }
                    stack.Push((child, at, inner));
                }
                at += slot.FullWidth;
            }
        }
    }

    // How many parameters a function or an `init` takes, and the slot of its name.
    static (int Count, int Name)? ParametersOf(GreenNode node) =>
        node.Kind switch
        {
            FunctionDeclaration => (
                Count(node.GetSlot(FunctionDeclarationSyntax.ParametersSlot)),
                FunctionDeclarationSyntax.NameSlot
            ),
            InitDeclaration => (
                Count(node.GetSlot(InitDeclarationSyntax.ParametersSlot)),
                InitDeclarationSyntax.InitKeywordSlot
            ),
            _ => null,
        };

    // A separated list holds its elements and the commas between them.
    static int Count(GreenElement? parameters) =>
        parameters is GreenNode list && list.GetSlot(ParameterListSyntax.ParametersSlot) is GreenNode { SlotCount: var slots }
            ? (slots + 1) / 2
            : 0;

    // Where the text of the token at a slot of a node is.
    static TextSpan SpanOf(GreenNode node, int position, int slot)
    {
        for (var i = 0; i < slot; i++)
            position += node.GetSlot(i)?.FullWidth ?? 0;
        var token = (GreenToken)node.GetSlot(slot)!;
        return new(position + token.LeadingWidth, token.Text.Length);
    }
}
