using System.Collections.Immutable;

namespace Cartable.Syntax;

/// <summary>What <see cref="Formatter.Format(SyntaxTree, FormatOptions)"/> gives: the canonical text and its findings.</summary>
/// <param name="Text">The canonical text, with one final line break.</param>
/// <param name="Findings">The limits that the text goes over, in the order of the text.</param>
public sealed record FormattedText(string Text, ImmutableArray<StyleFinding> Findings);
