using System.Collections;
using System.Globalization;
using Cartable.Cli.Localization;
using Cartable.Cli.Output;
using Cartable.Syntax;
using Cartable.Tests;
using Spectre.Console;
using Xunit;

namespace Cartable.Cli.Tests;

/// <summary>The languages of the cartable command: English and French, chosen by the system or --lang.</summary>
public sealed class LanguageTests : CartableRunner
{
    static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    [Fact]
    public void The_language_of_the_system_is_the_default()
    {
        var (code, output, _) = CartableOn(French, "--help");
        Assert.Equal(ExitCode.Success, code);
        Assert.Contains("Commandes :", output);
        Assert.Contains("Codes de sortie :", output);
    }

    [Fact]
    public void Lang_chooses_the_language_whatever_the_system()
    {
        Assert.Contains("Commandes :", CartableOn(TestCulture.English, "--lang", "fr", "--help").Output);
        Assert.Contains("Commands:", CartableOn(French, "--lang=en", "--help").Output);
        Assert.Contains("Commands:", CartableOn(CultureInfo.GetCultureInfo("de-DE"), "--help").Output); // no German: English
    }

    [Fact]
    public void Errors_and_counts_follow_the_language()
    {
        Write("a.race", "private fn main()\n    x: int = 1\n");
        Write("b.race", "private fn main()\n    pass\n");
        Write("c.race", "private fn main()\n    pass\n");
        var (code, output, error) = CartableOn(French, "fmt", Folder);
        Assert.Equal(ExitCode.Failure, code);
        Assert.StartsWith("erreur[invalid-declaration] : Race déclare un nom avec `is`, pas avec `=`", error);
        Assert.Matches(
            @"^erreur : 1 fichier laissé tel quel car il a des erreurs, 2 déjà formatés \(\d+,\d\d s\)\n"
                + @"Lancez cartable explain invalid-declaration pour savoir pourquoi\.\n$",
            output
        );
    }

    // The order: --lang, then CARTABLE_LANG, then the system; a tag falls back to its language.
    [Theory]
    [InlineData("en", null, new[] { "--lang", "fr", "--help" }, "Commandes :")]
    [InlineData("en", null, new[] { "--lang", "fr-CA", "--help" }, "Commandes :")]
    [InlineData("en", null, new[] { "--lang", "FR", "--help" }, "Commandes :")]
    [InlineData("en", "fr", new[] { "--help" }, "Commandes :")]
    [InlineData("fr", "en", new[] { "--help" }, "Commands:")]
    [InlineData("en", "fr", new[] { "--lang", "en", "--help" }, "Commands:")]
    [InlineData("fr-CA", null, new[] { "--help" }, "Commandes :")]
    [InlineData("fr", "de", new[] { "--help" }, "Commandes :")]
    [InlineData("fr", "not a tag", new[] { "--help" }, "Commandes :")]
    public void The_language_comes_from_lang_then_CARTABLE_LANG_then_the_system(
        string system,
        string? environment,
        string[] args,
        string expected
    ) => Assert.Contains(expected, CartableWith(CultureInfo.GetCultureInfo(system), environment, args).Output);

    [Fact]
    public void A_language_Cartable_does_not_speak_is_a_usage_error()
    {
        var (code, _, error) = Cartable("--lang", "de", "fmt");
        Assert.Equal(ExitCode.Usage, code);
        Assert.StartsWith(
            $"error[invalid-command-line]: `de` is not a language of Cartable: choose en, fr  {DiagnosticCatalog.InvalidCommandLine.Code}\n",
            error
        );
    }

    [Fact]
    public void Cartable_with_only_a_language_shows_the_help_in_that_language()
    {
        var (code, output, error) = Cartable("--lang", "fr");
        Assert.Equal(ExitCode.Usage, code);
        Assert.Empty(output);
        Assert.Contains("Commandes :", error);
    }

    // --lang has done its work before the command line is parsed: it combines with options that stand alone.
    [Fact]
    public void Lang_combines_with_version()
    {
        var (code, output, _) = CartableOn(French, "--lang", "en", "--version");
        Assert.Equal(ExitCode.Success, code);
        Assert.StartsWith("cartable ", output);
    }

    [Fact]
    public void Run_gives_the_language_back()
    {
        Cartable("--lang", "fr", "--version");
        Assert.Equal("en", CultureInfo.CurrentUICulture.Name);
    }

    public static TheoryData<string> Translations() => new(Languages.Supported.Skip(1).Select(language => language.Name));

    [Theory]
    [MemberData(nameof(Translations))]
    public void A_translation_has_every_text_with_the_same_holes(string language)
    {
        var english = Texts(CultureInfo.InvariantCulture);
        var translation = Texts(CultureInfo.GetCultureInfo(language));
        Assert.Equal(Enum.GetNames<UiText>().Order(), english.Keys.Order());
        Assert.Equal(english.Keys.Order(), translation.Keys.Order());
        Assert.All(english, entry =>
            Assert.Equal(Templates.Arguments(entry.Value), Templates.Arguments(translation[entry.Key]))
        );
    }

    // A language written from right to left aligns its text on the right of a terminal; code stays on the left.
    [Fact]
    public void Right_to_left_languages_align_text_on_the_right()
    {
        var writer = new StringWriter();
        var console = AnsiConsole.Create(
            new AnsiConsoleSettings
            {
                Out = new AnsiConsoleOutput(writer),
                Ansi = AnsiSupport.No,
                ColorSystem = ColorSystemSupport.NoColors,
                Interactive = InteractionSupport.Yes,
                // As Terminal does: a CI service must not turn this console into a non-interactive one.
                Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false },
            }
        );
        console.Profile.Width = 20;
        var ui = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ar");
        try
        {
            console.WriteParts(("text", Theme.Plain));
            console.WriteCode(("code", Theme.Plain));
        }
        finally
        {
            CultureInfo.CurrentUICulture = ui;
        }
        Assert.Equal(
            ["                text", "code"],
            writer.ToString().ReplaceLineEndings("\n").TrimEnd('\n').Split('\n').Select(line => line.TrimEnd())
        );
    }

    static Dictionary<string, string> Texts(CultureInfo culture) =>
        Ui
            .Resources.GetResourceSet(culture, createIfNotExists: true, tryParents: false)!
            .Cast<DictionaryEntry>()
            .ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!);
}
