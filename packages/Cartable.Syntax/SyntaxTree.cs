using System.Collections.Immutable;

namespace Cartable.Syntax;

/// <summary>A parsed source file: its text, its tree, and the problems found in it.</summary>
public sealed class SyntaxTree
{
    SyntaxTree(string text, CompilationUnitSyntax root, ImmutableArray<Diagnostic> diagnostics)
    {
        Text = text;
        Root = root;
        Diagnostics = diagnostics;
    }

    /// <summary>The source text, exactly as it was given to <see cref="Parse"/>.</summary>
    public string Text { get; }

    /// <summary>The whole file, even when it has errors: <c>Root.ToFullString()</c> is always <see cref="Text"/>.</summary>
    public CompilationUnitSyntax Root { get; }

    /// <summary>The lexical, layout and syntax errors, in source order, at most one per line.</summary>
    public ImmutableArray<Diagnostic> Diagnostics { get; }

    /// <summary>Reads a source file: lexing, layout, then parsing (docs/architecture.md, the pipeline).</summary>
    /// <param name="text">The source, as it is in its file: LF or CRLF line endings, any content.</param>
    /// <returns>
    /// The tree of the whole text and its diagnostics. Invalid input gives diagnostics, never an exception, and the tree
    /// still holds every character of the text.
    /// </returns>
    /// <example>
    /// <code>
    /// var tree = SyntaxTree.Parse("private fn main()\n    print(1)\n");
    /// var function = (FunctionDeclarationSyntax)tree.Root.Declarations[0];
    /// Console.WriteLine(function.Name.Text); // main
    /// </code>
    /// </example>
    /// <remarks>The tree is immutable and can be read from several threads; red nodes are created on first read.</remarks>
    public static SyntaxTree Parse(string text)
    {
        var (lexed, lexerDiagnostics) = Lexer.Lex(text);
        var (tokens, layoutDiagnostics) = Layout.Apply(lexed);
        int[] earlierErrors = [.. lexerDiagnostics.Concat(layoutDiagnostics).Select(d => d.Span.Start).Order()];
        var (root, parserDiagnostics) = Parser.Parse(tokens, earlierErrors);
        // One error per line, the first one: what a later phase or a later column of the line finds follows from it,
        // such as an expression missing where a bad character stands, or a `;` after `int x = 5`. The line of a second
        // place is taken too: a bracket closed there explains what the parser finds on it. A second mistake of a line
        // shows once the first is fixed.
        var found = lexerDiagnostics.Concat(layoutDiagnostics).Concat(parserDiagnostics).OrderBy(d => d.Span.Start);
        var lines = new HashSet<int>();
        var diagnostics = ImmutableArray.CreateBuilder<Diagnostic>();
        foreach (var diagnostic in found)
        {
            if (!lines.Add(DiagnosticFormatter.LineOf(diagnostic.Span.Start, text)))
                continue;
            if (diagnostic.Related is { } related)
                lines.Add(DiagnosticFormatter.LineOf(related.Start, text));
            diagnostics.Add(diagnostic);
        }
        return new(text, (CompilationUnitSyntax)SyntaxNode.CreateRed(root, null, 0), diagnostics.ToImmutable());
    }
}
