using System.Globalization;
using System.Resources;

namespace Cartable.Syntax;

/// <summary>
/// The texts of the compiler's messages in every language: <c>Resources/Messages.resx</c> in English, and a satellite
/// assembly for each translation, chosen by <c>cartable --lang</c>, <c>CARTABLE_LANG</c> or the system. Each text is an
/// ICU MessageFormat template (<see cref="Languages.Format"/>). A message is its key, what is wrong; it may have parts,
/// the keys <c>Key_help</c>, what to write, <c>Key_note</c>, why, and <c>Key_label</c>, what its second place shows.
/// </summary>
internal static class Messages
{
    internal static readonly ResourceManager Resources = new("Cartable.Syntax.Resources.Messages", typeof(Messages).Assembly);

    /// <summary>The parts a message may have, each the suffix of its key.</summary>
    internal static readonly string[] Parts = ["help", "note", "label"];

    /// <summary>The template of a message, in a language or else in English.</summary>
    public static string Template(MessageId message, CultureInfo culture) =>
        Resources.GetString(message.ToString(), culture)
        ?? throw new InvalidOperationException($"The message {message} is missing from Resources/Messages.resx.");

    /// <summary>A message in a language, its holes filled with its arguments in that language.</summary>
    public static string Format(MessageId message, CultureInfo culture, IEnumerable<MessageArgument> arguments) =>
        Languages.Format(Template(message, culture), culture, [.. Values(arguments, culture)]);

    /// <summary>
    /// A part of a message in a language, <c>help</c>, <c>note</c> or <c>label</c>, its holes filled with the arguments
    /// of the message; null when the message has no such part, or when the branch of a select it takes is empty.
    /// </summary>
    public static string? FormatPart(
        MessageId message,
        string part,
        CultureInfo culture,
        IEnumerable<MessageArgument> arguments
    ) =>
        Resources.GetString($"{message}_{part}", culture) is { } template
        && Languages.Format(template, culture, [.. Values(arguments, culture)]) is { Length: > 0 } text
            ? text
            : null;

    /// <summary>
    /// The values of the holes of a message: the text of each argument and, for a phrase, its gender in the language
    /// as <c>{name}_gender</c>, from the key <c>Phrase..._gender</c> or else <c>other</c>, so that a language can agree
    /// with it.
    /// </summary>
    internal static IEnumerable<(string Name, object Value)> Values(IEnumerable<MessageArgument> arguments, CultureInfo culture)
    {
        foreach (var argument in arguments)
        {
            yield return (
                argument.Name,
                argument.IsKey ? new MessageKey(argument.Text)
                : argument.IsNumber ? int.Parse(argument.Text, CultureInfo.InvariantCulture)
                : argument.ToString(culture)
            );
            if (argument.Phrase is { } phrase)
                yield return (
                    argument.Name + "_gender",
                    new MessageKey(Resources.GetString($"{phrase}_gender", culture) ?? "other")
                );
        }
    }
}
