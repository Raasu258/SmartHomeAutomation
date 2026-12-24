using System.Globalization;

namespace SmartHomeAutomation.Localization.Tests;

public class TextsTests
{
    [Theory]
    [InlineData("de", "Speichern")]
    [InlineData("en", "Save")]
    [InlineData("en-GB", "Save")]        // Browser schicken oft das Land mit
    [InlineData("fr", "Speichern")]      // unbekannt: lieber Deutsch als gar nichts
    public void Text_FollowsTheLanguage(string culture, string expected) =>
        Assert.Equal(expected, In(culture, () => T("Speichern")));

    [Theory]
    [InlineData("de", "1,5 EL Öl dosieren")]
    [InlineData("en", "Dispense 1.5 tbsp Öl")]   // Reihenfolge und Dezimalzeichen wechseln, der Name bleibt
    public void Values_AreInsertedAndFormatted(string culture, string expected) =>
        Assert.Equal(expected, In(culture, () => T($"{1.5m:0.###} {T("EL")} {"Öl"} dosieren")));

    [Fact]
    public void DateFormat_IsPartOfTheTranslation()
    {
        var day = new DateOnly(2026, 12, 24);
        Assert.Equal("24.12.", In("de", () => T($"{day:dd.MM.}")));
        Assert.Equal("24 Dec", In("en", () => T($"{day:dd.MM.}")));
    }

    // Namen dürfen Klammern enthalten, auch im festen Text.
    [Fact]
    public void Braces_AreNotPlaceholders()
    {
        var name = "{0} {x}";
        Assert.Equal("{fest} {0} {x}", T($"{{fest}} {name}"));
    }

    [Fact]
    public void UnknownText_StaysAsItIs() => Assert.Equal("Xyz", In("en", () => T("Xyz")));

    private static string In(string culture, Func<string> text)
    {
        var before = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            return text();
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = before;
        }
    }
}
