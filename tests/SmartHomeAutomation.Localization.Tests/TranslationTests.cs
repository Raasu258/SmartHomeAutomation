using System.Text.RegularExpressions;

namespace SmartHomeAutomation.Localization.Tests;

// Schlägt einer dieser Tests fehl, steht in der Meldung, was in wwwroot/lang/<Sprache>.json zu tun ist.
public partial class TranslationTests
{
    // Deutsch braucht keine Datei, der deutsche Text steht im Code.
    public static TheoryData<string> Translated => new(Languages.All.Select(l => l.Code).Where(c => c != "de"));

    private static readonly ILookup<string, string> InSource = SourceTexts.FindAll();

    [Theory, MemberData(nameof(Translated))]
    public void EveryTextIsTranslated(string language)
    {
        var translations = Texts.Load(language);
        var missing = InSource.Where(t => !translations.ContainsKey(t.Key)).Select(t => $"{t.Key}   ({t.First()})").Order().ToList();
        Assert.True(missing.Count == 0, $"Fehlt in {language}.json:\n{string.Join("\n", missing)}");
    }

    [Fact]
    public void PagesHaveNoTextWithoutT()
    {
        var forgotten = SourceTexts.FindAllForgotten().Select(t => $"{t.Key}   ({t.First()})").ToList();
        Assert.True(forgotten.Count == 0, $"Statt \"Text\" gehört @T(\"Text\") in die Seite:\n{string.Join("\n", forgotten)}");
    }

    [Theory, MemberData(nameof(Translated))]
    public void NothingIsLeftOver(string language)
    {
        var unused = Texts.Load(language).Keys.Where(key => !InSource.Contains(key)).ToList();
        Assert.True(unused.Count == 0, $"Steht in {language}.json, aber nicht mehr im Code:\n{string.Join("\n", unused)}");
    }

    // Die Reihenfolge darf sich ändern ("{1} of {0}"), aber kein Wert darf fehlen oder dazukommen.
    [Theory, MemberData(nameof(Translated))]
    public void TranslationsUseTheSameValues(string language)
    {
        var wrong = Texts.Load(language).Where(t => !Numbers(t.Key).SetEquals(Numbers(t.Value))).Select(t => t.Key).ToList();
        Assert.True(wrong.Count == 0, $"Andere Platzhalter als im Code in {language}.json:\n{string.Join("\n", wrong)}");
    }

    private static HashSet<string> Numbers(string text) => Placeholder().Matches(text).Select(m => m.Groups[1].Value).ToHashSet();

    [GeneratedRegex(@"\{(\d+)(:[^}]*)?\}")] private static partial Regex Placeholder();
}
