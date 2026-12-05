using System.Collections;
using System.Globalization;
using Xunit;

namespace Cartable.Syntax.Tests;

/// <summary>
/// The message catalog: every message exists in every language, with the same arguments, and is
/// a valid ICU MessageFormat template; plurals follow the CLDR rules of each language.
/// </summary>
public sealed class MessagesTests
{
    static Dictionary<string, string> Templates(CultureInfo culture) =>
        Messages
            .Resources.GetResourceSet(culture, createIfNotExists: true, tryParents: false)!
            .Cast<DictionaryEntry>()
            .ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!);

    // Every message has a template, and every other key is a part of one: `Message_help`, `Message_note`,
    // `Message_label`.
    [Fact]
    public void English_has_a_template_for_every_message_and_its_parts_and_nothing_else()
    {
        var keys = Templates(CultureInfo.InvariantCulture).Keys;
        Assert.Empty(Enum.GetNames<MessageId>().Except(keys));
        Assert.All(keys.Except(Enum.GetNames<MessageId>()), key =>
            Assert.True(
                key.LastIndexOf('_') is > 0 and var underscore
                    && Enum.IsDefined(typeof(MessageId), key[..underscore])
                    && Messages.Parts.Contains(key[(underscore + 1)..]),
                $"{key} is neither a message nor a part of one"
            )
        );
    }

    public static TheoryData<string> Translations() => new(Languages.Supported.Skip(1).Select(language => language.Name));

    [Theory]
    [MemberData(nameof(Translations))]
    public void A_translation_has_every_message_with_the_same_arguments(string language)
    {
        var english = Templates(CultureInfo.InvariantCulture);
        var translation = Templates(CultureInfo.GetCultureInfo(language));
        Assert.Equal(english.Keys.Order(), translation.Keys.Order());
        Assert.All(english, entry =>
            Assert.Equal(
                Cartable.Tests.Templates.Arguments(entry.Value),
                Cartable.Tests.Templates.Arguments(translation[entry.Key])
            )
        );
    }

    public static TheoryData<string> Languages_and_pseudo_languages() =>
        new(Languages.Supported.Append(Languages.Accented).Append(Languages.RightToLeft).Select(language => language.Name));

    // Each template, of a message or of a part, is valid ICU MessageFormat: it formats with a value of the right kind
    // for each argument.
    [Theory]
    [MemberData(nameof(Languages_and_pseudo_languages))]
    public void Every_message_formats_in_every_language(string language)
    {
        var culture = CultureInfo.GetCultureInfo(language);
        Assert.All(Templates(CultureInfo.InvariantCulture).Keys, key =>
        {
            var template = Messages.Resources.GetString(key, culture)!;
            (string, object)[] arguments =
            [
                .. Cartable
                    .Tests.Templates.Arguments(template)
                    .Select(argument =>
                        (
                            argument.Key,
                            argument.Value switch
                            {
                                Cartable.Tests.Templates.Kind.Number => (object)2,
                                Cartable.Tests.Templates.Kind.Key => new MessageKey("other"),
                                _ => "x",
                            }
                        )
                    ),
            ];
            Assert.NotEmpty(Languages.Format(template, culture, arguments));
        });
    }

    [Fact]
    public void A_message_is_written_in_the_language_asked_for_with_its_phrases()
    {
        var diagnostic = Assert.Single(SyntaxTree.Parse("private fn main()\n    for x\n        pass\n").Diagnostics);
        Assert.Equal("Expected `in`, found the end of the line.", diagnostic.GetMessage(CultureInfo.GetCultureInfo("en")));
        Assert.Equal("Attendu : `in`, trouvé : la fin de la ligne.", diagnostic.GetMessage(CultureInfo.GetCultureInfo("fr")));
        Assert.Equal(
            diagnostic.GetMessage(CultureInfo.GetCultureInfo("en")),
            diagnostic.GetMessage(CultureInfo.GetCultureInfo("de"))
        );
    }

    const string Categories = "{n, plural, zero {zero} one {one} two {two} few {few} many {many} other {other}}";

    // The values that reach every CLDR category of languages such as Arabic or Russian, with the category CLDR gives
    // in each language: English has one and other, French one (0 and 1, and 1.5), many and other.
    [Theory]
    [InlineData("en", "0 1 2 3 5 11 21 100 1000000 1.5", "other one other other other other other other other other")]
    [InlineData("fr", "0 1 2 3 5 11 21 100 1000000 1.5", "one one other other other other other other many one")]
    public void Plurals_follow_the_rules_of_CLDR(string language, string values, string categories) =>
        Assert.Equal(
            categories.Split(' '),
            values
                .Split(' ')
                .Select(value =>
                    Languages.Format(
                        Categories,
                        CultureInfo.GetCultureInfo(language),
                        ("n", decimal.Parse(value, CultureInfo.InvariantCulture))
                    )
                )
        );

    [Theory]
    [InlineData("en", "1 2 3 4 11 12 13 21 22 101", "1st 2nd 3rd 4th 11th 12th 13th 21st 22nd 101st")]
    [InlineData("fr", "1 2 3 11", "1er 2e 3e 11e")]
    public void Ordinals_follow_the_rules_of_CLDR(string language, string values, string ordinals)
    {
        var template =
            language == "en"
                ? "{n, selectordinal, one {#st} two {#nd} few {#rd} other {#th}}"
                : "{n, selectordinal, one {#er} other {#e}}";
        Assert.Equal(
            ordinals.Split(' '),
            values
                .Split(' ')
                .Select(value =>
                    Languages.Format(
                        template,
                        CultureInfo.GetCultureInfo(language),
                        ("n", int.Parse(value, CultureInfo.InvariantCulture))
                    )
                )
        );
    }

    // A plural follows the language the text is written in: a system in Russian, whose 21 is `one`, shows English.
    [Fact]
    public void A_language_without_a_translation_takes_the_plurals_of_English() =>
        Assert.Equal(
            "21 files",
            Languages.Format("{n, plural, one {# file} other {# files}}", CultureInfo.GetCultureInfo("ru"), ("n", 21))
        );

    [Fact]
    public void Braces_are_quoted_and_a_lone_apostrophe_is_text() =>
        Assert.Equal(
            "l'accolade `{` et `}}` de `{x}`",
            Languages.Format("l'accolade `'{'` et `'}}'` de `{code}`", CultureInfo.GetCultureInfo("fr"), ("code", "{x}"))
        );

    [Fact]
    public void A_select_agrees_with_a_key() =>
        Assert.Equal(
            "la fin est attendue",
            Languages.Format(
                "{what} est {what_gender, select, feminine {attendue} other {attendu}}",
                CultureInfo.GetCultureInfo("fr"),
                ("what", "la fin"),
                ("what_gender", new MessageKey("feminine"))
            )
        );

    // The pieces let the command line style each value, wherever the language puts it.
    [Fact]
    public void The_pieces_name_their_holes()
    {
        Assert.Equal(
            [("Run ", null), ("cartable fmt", "command"), (" to format them.", null)],
            Languages.FormatParts(
                "Run {command} to format {count, plural, one {it} other {them}}.",
                CultureInfo.GetCultureInfo("en"),
                ("command", "cartable fmt"),
                ("count", 2)
            )
        );
    }

    // In a language written from right to left, a value keeps its own direction (UAX #9, FSI and PDI).
    [Fact]
    public void A_value_is_isolated_in_a_right_to_left_language() =>
        Assert.Equal("a \u2068main.race\u2069", Languages.Format("a {path}", Languages.RightToLeft, ("path", "main.race")));

    [Fact]
    public void The_accented_pseudo_language_accents_and_lengthens_outside_code() =>
        Assert.Equal("Rüñ `cartable` ñöw······", Languages.Format("Run `cartable` now", Languages.Accented));

    [Theory]
    [InlineData("abc", 3)]
    [InlineData("日本語", 6)]
    [InlineData("é", 1)]
    [InlineData("🙂", 2)]
    [InlineData("a‍b", 2)]
    [InlineData("a⃝", 1)]
    public void Display_width_counts_columns_on_screen(string text, int width) => Assert.Equal(width, DisplayWidth.Of(text));
}
