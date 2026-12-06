using System.Collections.Immutable;

namespace Cartable.Syntax;

/// <summary>What <see cref="Formatter.Format(SyntaxTree, FormatOptions)"/> gives: the canonical text and its findings.</summary>
/// <param name="Text">The canonical text, with one final line break.</param>
/// <param name="Findings">
/// The limits that the text goes over, as warnings of the style family placed in <paramref name="Text"/>, in its order.
/// </param>
public sealed record FormattedText(string Text, ImmutableArray<Diagnostic> Findings);
