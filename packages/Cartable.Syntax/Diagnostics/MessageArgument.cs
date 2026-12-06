using System.Globalization;

namespace Cartable.Syntax;

/// <summary>
/// A value of a diagnostic message: <see cref="Text"/> quoted from the source, the same in every language, or a
/// <see cref="Phrase"/> of the message catalog, such as "the end of the line", translated with the message. A key
/// (<see cref="IsKey"/>) also chooses a branch of a <c>select</c> in the template, and a number (<see cref="IsNumber"/>)
/// of a <c>plural</c>.
/// </summary>
public readonly record struct MessageArgument(
    string Name,
    string Text,
    MessageId? Phrase = null,
    bool IsKey = false,
    bool IsNumber = false
)
{
    /// <summary>A value quoted from the source, the same in every language: <c>("found", "`;`")</c>.</summary>
    /// <param name="argument">The name of the hole it fills, and its text.</param>
    public static implicit operator MessageArgument((string Name, string Text) argument) => new(argument.Name, argument.Text);

    /// <summary>A phrase of the message catalog, written in the language of the message that holds it.</summary>
    /// <param name="name">The name of the hole it fills.</param>
    /// <param name="phrase">The phrase, such as <see cref="MessageId.PhraseEndOfLine"/>.</param>
    /// <returns>An argument whose <see cref="Text"/> is empty: the phrase gives its text.</returns>
    public static MessageArgument Of(string name, MessageId phrase) => new(name, "", phrase);

    /// <summary>A word of the source that chooses a branch of a <c>select</c>: <c>class</c>, <c>struct</c>.</summary>
    /// <param name="name">The name of the hole it fills.</param>
    /// <param name="key">The word, as the template names its branch.</param>
    /// <returns>An argument whose <see cref="Text"/> is the word.</returns>
    public static MessageArgument Key(string name, string key) => new(name, key, IsKey: true);

    /// <summary>A count that chooses a branch of a <c>plural</c> in the template: how many lines, how many statements.</summary>
    /// <param name="name">The name of the hole it fills.</param>
    /// <param name="count">The count.</param>
    /// <returns>An argument whose <see cref="Text"/> is the count, in digits.</returns>
    public static MessageArgument Number(string name, int count) =>
        new(name, count.ToString(CultureInfo.InvariantCulture), IsNumber: true);

    /// <summary>
    /// The value in a language. A text of the source shows on one line, a line break and the spaces after it as one
    /// space; a tab shows as a space, and a control character or one that changes the direction of the text as U+FFFD,
    /// so that it cannot drive the terminal.
    /// </summary>
    public string ToString(CultureInfo culture) =>
        Phrase is { } phrase
            ? Languages.Format(Messages.Template(phrase, culture), culture)
            : SyntaxFacts.Visible(Text.Contains('\n') ? OneLine(Text) : Text);

    static string OneLine(string text) =>
        string.Join(' ', text.Split('\n').Select((line, i) => (i == 0 ? line : line.TrimStart(' ', '\t')).TrimEnd('\r')));
}
