using System.Collections.Immutable;
using System.Globalization;

namespace Cartable.Syntax;

/// <summary>
/// A problem found in a source text: an entry of the catalog (<see cref="DiagnosticCatalog"/>), where it is, and its
/// message. The message says what is wrong and how to fix it, in Race terms (roadmap: errors are part of the product);
/// it is written when it is shown, in the language asked for, from <see cref="Message"/> and its
/// <see cref="Arguments"/>.
/// </summary>
/// <param name="Descriptor">What is wrong: its slug, its code and its severity.</param>
/// <param name="Message">The message, among those of the entry, that fits this case.</param>
/// <param name="Arguments">The values of the holes of the message.</param>
/// <param name="Span">Where the problem is in the source.</param>
public sealed record Diagnostic(
    DiagnosticDescriptor Descriptor,
    MessageId Message,
    ImmutableArray<MessageArgument> Arguments,
    TextSpan Span
)
{
    /// <summary>The code that files the entry, the same in every language: <c>3015</c>.</summary>
    public string Code => Descriptor.Code;

    /// <summary>The name of the entry, the same in every language, that the output shows: <c>invalid-declaration</c>.</summary>
    public string Slug => Descriptor.Slug;

    /// <summary>The message in a language.</summary>
    /// <param name="culture">The language; the current UI language when null.</param>
    public string GetMessage(CultureInfo? culture = null) =>
        Messages.Format(Message, culture ?? CultureInfo.CurrentUICulture, Arguments);
}
