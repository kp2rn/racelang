using System.Text;
using Cartable.Syntax.Green;
using static Cartable.Syntax.SyntaxKind;

namespace Cartable.Syntax;

/// <summary>
/// <c>cartable fmt</c>: prints a tree in the canonical form of spec 3.5. Indentation comes from the blocks, spaces from
/// the role of each token, and line breaks inside brackets and before chain lines from the author; a bracketed list
/// written over several lines gets one element per line and a trailing comma. A line too long is broken at its lists and
/// chains as an author would. Comments and single blank lines are kept, and RaceDoc tags are aligned (racedoc.md,
/// section 3).
/// </summary>
public sealed partial class Formatter
{
    // How many blank lines go before a line: none, exactly one, or the author's choice of zero or one.
    enum BlankLines
    {
        None,
        One,
        Keep,
    }

    readonly int indentWidth;
    readonly StringBuilder output = new();
    readonly HashSet<GreenToken> lineStarts = new(ReferenceEqualityComparer.Instance);
    readonly HashSet<GreenNode> spanningLists = new(ReferenceEqualityComparer.Instance);

    // Of each open bracket: the indentation of its line, and the anchor of its expression, which goes on after it.
    readonly Stack<(int Base, int Anchor)> brackets = new();

    // Of each open block, the column of its lines in the source, read at its first token: -1 until then. The blocks that
    // ended since the last token, innermost first, with that column and their level: a comment as deep as one of them
    // ends it, and stays in it.
    readonly Stack<int> blockColumns = new();
    readonly List<(int Column, int Level)> endedBlocks = [];
    int? elementLevel; // of the elements of the list whose closing bracket is being written, over several lines
    int level; // blocks open
    int? pendingIndent; // the indentation of the next line, when a list or a kept break sets it
    int lineIndent; // indentation of the current line
    int anchor; // indentation of the line where the current expression started, for chain lines
    bool atLineStart = true;
    bool mustBreak; // the last token ended with a comment
    int commentAt; // where that comment starts in the output, with the spaces before it
    Role previous = Role.Layout;
    BlankLines nextBlankLines = BlankLines.None;

    Formatter(GreenNode root, FormatOptions options, HashSet<GreenToken> broken, Breaks? breaks)
    {
        indentWidth = options.IndentSize;
        this.breaks = breaks;
        // The tokens that start a line in the source. Layout tokens have no text and start nothing. What follows a block
        // starts a line because the block ends there, which says nothing of the author's choice. A comma with a comment
        // above it counts: a list on one line drops its last comma, and the comment would go with it. A token that the
        // line width breaks before counts as one that the author did.
        GreenToken? before = null;
        var afterBlock = false;
        // The same walk finds the lists that span lines, once each. Lines join inside `<...>` only when a bracket holds
        // it (spec 3.4): a list of `<` spans lines when one of its elements starts a line, not when a bracket in an
        // element does; a list of `(`, `[` or `{` when any token in it does, except in the block of a lambda. `starts`
        // counts the lines started so far, those in a block that has ended aside; `elementOf` is the list of `<` whose
        // element starts with the next token.
        var starts = 0;
        GreenNode? elementOf = null;
        // The nodes being read, each with its next slot, the count when it was entered, and whether it is a list of `<`:
        // on a stack, not in a recursion, as a long chain is a deep tree.
        var stack = new Stack<(GreenNode Node, int Slot, int Starts, bool Angle)>([(root, 0, 0, false)]);
        while (stack.TryPop(out var top))
        {
            var (node, slot, entered, angle) = top;
            if (slot == node.SlotCount)
            {
                if (node.Kind == Block)
                    starts = entered;
                else if (node.Kind == List && !angle && starts > entered)
                    spanningLists.Add(node);
                continue;
            }
            stack.Push((node, slot + 1, entered, angle));
            switch (node.GetSlot(slot))
            {
                case GreenNode child:
                    if (angle)
                        elementOf = node;
                    var opensAngle =
                        child.Kind == List
                        && slot > 0
                        && node.GetSlot(slot - 1) is GreenToken { Kind: LessThanToken } open
                        && IsOpener(open, node.Kind);
                    stack.Push((child, 0, starts, opensAngle));
                    break;
                case GreenToken { Text.Length: 0 } token:
                    afterBlock |= token.Kind == DedentToken;
                    elementOf = null;
                    break;
                case GreenToken token:
                    if (
                        broken.Contains(token)
                        || (!afterBlock || token.Kind == CommaToken && HasComment(token))
                            && (
                                before is null
                                || before.TrailingTrivia is [.., { Kind: EndOfLineTrivia }]
                                || token.LeadingTrivia.Any(trivia => trivia.Kind == EndOfLineTrivia)
                            )
                    )
                    {
                        lineStarts.Add(token);
                        starts++;
                        if ((angle ? node : elementOf) is { } list)
                            spanningLists.Add(list);
                    }
                    afterBlock = false;
                    before = token;
                    elementOf = null;
                    break;
            }
        }
    }

    /// <summary>The canonical text of a file (spec 3.5) with the default options: what <c>cartable fmt</c> writes.</summary>
    /// <param name="tree">A parsed file.</param>
    /// <returns>The canonical text, with one final line break; null when the tree has errors, never formatted.</returns>
    /// <exception cref="InvalidOperationException">
    /// The canonical text does not read as the tree: a bug of the formatter, checked before the text is given.
    /// </exception>
    /// <example>
    /// <code>
    /// var text = Formatter.Format(SyntaxTree.Parse("private fn  main( )\n  print( 1 )\n"));
    /// // "private fn main()\n    print(1)\n"
    /// </code>
    /// </example>
    public static string? Format(SyntaxTree tree) => Format(tree, FormatOptions.Default)?.Text;

    /// <summary>
    /// The canonical text of a file (spec 3.5) with the options of its project, and the limits that the text goes over.
    /// </summary>
    /// <param name="tree">A parsed file.</param>
    /// <param name="options">The options, from the <c>.editorconfig</c> of the file.</param>
    /// <returns>The canonical text and its findings; null when the tree has errors, never formatted.</returns>
    /// <exception cref="InvalidOperationException">
    /// The canonical text does not read as the tree: a bug of the formatter, checked before the text is given.
    /// </exception>
    /// <example>
    /// <code>
    /// var result = Formatter.Format(SyntaxTree.Parse("private fn main()\n    print(1)\n"), new() { IndentSize = 2 });
    /// // result.Text is "private fn main()\n  print(1)\n", result.Findings is empty
    /// </code>
    /// </example>
    public static FormattedText? Format(SyntaxTree tree, FormatOptions options)
    {
        if (!tree.Diagnostics.IsEmpty)
            return null;
        var formatted = CheckedTree(tree, WriteWithin(tree.Root.Green, options));
        return new(formatted.Text, Findings(formatted, options));
    }

    void Write(GreenElement element, SyntaxKind owner)
    {
        if (element is GreenToken token)
        {
            WriteToken(token, RoleOf(token, owner));
            return;
        }
        var node = (GreenNode)element;
        switch (node.Kind)
        {
            case List:
                for (var i = 0; i < node.SlotCount; i++)
                    if (node.GetSlot(i) is { } child)
                        Write(child, owner);
                return;
            // The `!` below read tokens that Syntax.xml requires: a green node always has them, empty when missing.
            case CompilationUnit:
                WriteDeclarations(node.GetSlot(CompilationUnitSyntax.DeclarationsSlot) as GreenNode, top: true);
                Write(node.GetSlot(CompilationUnitSyntax.EndOfFileSlot)!, node.Kind);
                return;
            case MemberBlock:
                Write(node.GetSlot(MemberBlockSyntax.NewLineSlot)!, node.Kind);
                Write(node.GetSlot(MemberBlockSyntax.IndentSlot)!, node.Kind);
                WriteDeclarations(node.GetSlot(MemberBlockSyntax.MembersSlot) as GreenNode, top: false);
                Write(node.GetSlot(MemberBlockSyntax.DedentSlot)!, node.Kind);
                return;
            // No blank line between accessors, whatever the author wrote.
            case AccessorBlock:
                Write(node.GetSlot(AccessorBlockSyntax.IndentSlot)!, node.Kind);
                var accessors = (GreenNode)node.GetSlot(AccessorBlockSyntax.AccessorsSlot)!;
                for (var i = 0; i < accessors.SlotCount; i++)
                {
                    nextBlankLines = BlankLines.None;
                    Write(Element(accessors, i), node.Kind);
                }
                Write(node.GetSlot(AccessorBlockSyntax.DedentSlot)!, node.Kind);
                return;
            // A lambda's block is indented from the line of its `=>`, and the line after it goes back to that line.
            case Block when owner == LambdaExpression:
                var (outerLevel, arrowLine) = (level, lineIndent);
                level = arrowLine;
                Write(node, node.Kind);
                (level, pendingIndent) = (outerLevel, arrowLine);
                return;
            case Block or MatchExpression:
                var items = node.Kind == Block ? BlockSyntax.StatementsSlot : MatchExpressionSyntax.ArmsSlot;
                for (var i = 0; i < node.SlotCount; i++)
                {
                    if (i == items)
                        WriteLines(node.GetSlot(i) as GreenNode, node.Kind);
                    else if (node.GetSlot(i) is { } child)
                        Write(child, node.Kind);
                }
                return;
            // The lines of a hole that spans lines belong to its multi-line text, whose indentation is the author's.
            case Interpolation when Tokens(node).Any(lineStarts.Contains):
                output.Append(node.ToFullString().Replace("\r\n", "\n", StringComparison.Ordinal));
                previous = Role.TextInner;
                return;
        }
        // Every member starts with its modifiers (Syntax.xml, Member).
        if (IsMember(node.Kind) && node.GetSlot(0) is GreenNode { Kind: List } modifiers)
        {
            WriteModifiers(modifiers);
            WriteSlots(node, 1);
            return;
        }
        // A chain nests on its left, `a + b + c` or `a.b().c()`, as deep as it is long: its links are written from the
        // first one out, in a loop, each its first slot then the others, as a recursion would.
        var links = new Stack<GreenNode>();
        for (; node.GetSlot(0) is GreenNode first && WritesItsSlots(first); node = first)
            links.Push(node);
        WriteSlots(node, 0);
        while (links.TryPop(out var link))
            WriteSlots(link, 1);
    }

    // A node that Write writes slot by slot, from the first: none of the kinds above.
    static bool WritesItsSlots(GreenNode node) =>
        node.Kind is not (List or CompilationUnit or MemberBlock or AccessorBlock or Block or MatchExpression)
        && !IsMember(node.Kind);

    void WriteSlots(GreenNode node, int from)
    {
        for (var i = from; i < node.SlotCount; i++)
        {
            if (node.GetSlot(i) is not { } slot)
                continue;
            // A bracket, a list and its closing bracket: the list may be written over several lines.
            if (
                slot is GreenToken open
                && IsOpener(open, node.Kind)
                && i + 2 < node.SlotCount
                && node.GetSlot(i + 1) is null or GreenNode { Kind: List }
                && node.GetSlot(i + 2) is GreenToken close
            )
            {
                WriteBracketedList(open, node.GetSlot(i + 1) as GreenNode, close, node.Kind);
                i += 2;
                continue;
            }
            Write(slot, node.Kind);
        }
    }

    void WriteBracketedList(GreenToken open, GreenNode? list, GreenToken close, SyntaxKind owner)
    {
        WriteToken(open, RoleOf(open, owner));
        var children = list is null ? [] : Enumerable.Range(0, list.SlotCount).Select(i => Element(list, i)).ToList();
        var multiLine = list is { SlotCount: > 0 } && (lineStarts.Contains(close) || spanningLists.Contains(list));
        // A list on one line may break at its bracket and at its commas, which a text over several lines can put on
        // another line than the bracket.
        var point = !multiLine && list is not null && breaks?.Points.ContainsKey(list) == true;
        var opening = tokenStart;
        if (point)
            candidates.Add((opening, list!));
        var bracketBase = brackets.Peek().Base;
        for (var i = 0; i < children.Count; i++)
        {
            if (i % 2 == 1) // a separator
            {
                if (multiLine || i < children.Count - 1)
                {
                    Write(children[i], owner);
                    if (point)
                        candidates.Add((tokenStart, list!));
                }
                continue;
            }
            if (multiLine)
                BreakLine(bracketBase + 1);
            Write(children[i], owner);
            // Parentheses around one pattern or one type are no tuple: a comma there is an error. The comma goes before a
            // comment that ends the element's line.
            if (multiLine && i == children.Count - 1 && (i > 0 || owner is not (TuplePattern or TupleType)))
            {
                if (mustBreak && !atLineStart)
                {
                    output.Insert(commentAt, ',');
                    lineComments[^1]++;
                }
                else
                    WriteToken(new GreenToken(CommaToken, ",", [], []), Role.Comma);
            }
        }
        if (multiLine)
            BreakLine(bracketBase);
        // A comment above the closing bracket and deeper than it is the end of the list, and stays with its elements.
        elementLevel = multiLine ? bracketBase + 1 : null;
        WriteToken(close, Role.Close);
        elementLevel = null;
        if (point)
            listSpans[list!] = (opening, tokenStart);
    }

    // Declarations at the top of a file or in a type (spec 3.5): one blank line between them, none between two
    // `use` lines, variants, methods without a body or one-line constants written without a doc comment. Between two fields
    // the author's blank line stays.
    void WriteDeclarations(GreenNode? list, bool top)
    {
        GreenNode? before = null;
        for (var i = 0; list is not null && i < list.SlotCount; i++)
        {
            var declaration = (GreenNode)Element(list, i);
            nextBlankLines =
                before is null ? BlankLines.None
                : Compact(before) is { } kind && Compact(declaration) == kind
                    // A field may be a computed property: the author's single blank line stays.
                    ? kind == FieldDeclaration ? BlankLines.Keep
                        : BlankLines.None
                : BlankLines.One;
            Write(declaration, top ? CompilationUnit : MemberBlock);
            before = declaration;
        }
    }

    SyntaxKind? Compact(GreenNode declaration)
    {
        if (Tokens(declaration).First().LeadingTrivia.Any(trivia => trivia.Kind == DocCommentTrivia))
            return null;
        var oneLine = !Tokens(declaration)
            .Skip(1)
            .Any(token => lineStarts.Contains(token) || token.Kind == StringTextToken && token.Text.Contains('\n'));
        return declaration.Kind switch
        {
            // A property with accessors is set apart like a function.
            FieldDeclaration when declaration.GetSlot(FieldDeclarationSyntax.AccessorsSlot) is not null => null,
            UseDeclaration or FieldDeclaration or EnumVariant => declaration.Kind,
            FunctionDeclaration when declaration.GetSlot(FunctionDeclarationSyntax.BodySlot) is null => declaration.Kind,
            ConstDeclaration when oneLine => declaration.Kind,
            _ => null,
        };
    }

    // Statements and match arms keep the author's single blank lines, except before the first one.
    void WriteLines(GreenNode? list, SyntaxKind owner)
    {
        for (var i = 0; list is not null && i < list.SlotCount; i++)
        {
            nextBlankLines = i == 0 ? BlankLines.None : BlankLines.Keep;
            Write(Element(list, i), owner);
        }
    }

    // An element of a list is never null: GreenFactory.List takes only elements, and an empty list is null.
    static GreenElement Element(GreenNode list, int index) => list.GetSlot(index)!;

    // Spec 3.5: the visibility, then the other modifiers in this order. The comments above the declaration stay first.
    static readonly SyntaxKind[] ModifierOrder =
    [
        StaticKeyword,
        AbstractKeyword,
        SealedKeyword,
        VirtualKeyword,
        OverrideKeyword,
        PartialKeyword,
        ReadonlyKeyword,
        LazyKeyword,
        SharedKeyword,
        AtomicKeyword,
    ];

    void WriteModifiers(GreenNode list)
    {
        var modifiers = Enumerable.Range(0, list.SlotCount).Select(i => (GreenToken)Element(list, i)).ToList();
        // A visibility is not in the list: its index, -1, puts it first.
        var ordered = modifiers.OrderBy(token => Array.IndexOf(ModifierOrder, token.Kind)).ToList();
        for (var i = 0; i < ordered.Count; i++)
            WriteToken(
                ordered.SequenceEqual(modifiers)
                    ? ordered[i]
                    : new GreenToken(ordered[i].Kind, ordered[i].Text, i == 0 ? modifiers[0].LeadingTrivia : [], []),
                Role.Default
            );
    }
}
