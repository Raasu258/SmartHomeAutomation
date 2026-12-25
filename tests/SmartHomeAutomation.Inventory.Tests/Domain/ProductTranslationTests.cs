using System.Globalization;
using SmartHomeAutomation.Inventory.Application.Mappings;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Tests.Domain;

public class ProductTranslationTests
{
    private readonly Product _milk = new("Milch", MeasuringUnit.Milliliter, ProductOrigin.UserCreated);

    [Theory]
    [InlineData("de", "Milch")]   // keine deutsche Übersetzung: Originalname
    [InlineData("en", "Milk")]
    [InlineData("fr", "Milch")]
    public void Name_FollowsTheLanguage_AndFallsBackToTheOriginal(string language, string expected)
    {
        _milk.Translate("en", " Milk ");
        var dto = _milk.ToDto();

        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);

            Assert.Equal(expected, _milk.DisplayName);
            Assert.Equal(expected, dto.Name);   // dasselbe Dto: Die Sprache zählt beim Lesen, nicht beim Laden
            Assert.Equal("Milch", dto.OriginalName);
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }

    [Theory]
    [InlineData("milk", true)]
    [InlineData("ILCH", true)]
    [InlineData("Lait", false)]
    public void Search_FindsEveryLanguage(string text, bool found)
    {
        _milk.Translate("en", "Milk");

        Assert.Equal(found, _milk.ToDto().IsCalled(text));
    }

    [Fact]
    public void Blank_RemovesTheTranslation()
    {
        _milk.Translate("en", "Milk");
        _milk.Translate("en", " ");

        Assert.Empty(_milk.Translations);
    }

    [Fact]
    public void Replace_ChangesKeepsAndRemoves()
    {
        _milk.Translate("de", "Vollmilch");
        _milk.Translate("en", "Milk");

        _milk.ReplaceTranslations(new Dictionary<string, string> { ["en"] = "Whole milk" });
        Assert.Equal(("en", "Whole milk"), (_milk.Translations.Single().Language, _milk.Translations.Single().Name));

        _milk.ReplaceTranslations(null);
        Assert.Empty(_milk.Translations);
    }

    [Fact]
    public void UnknownLanguageOrTooLongName_Throws()
    {
        Assert.Throws<ArgumentException>(() => _milk.Translate("xx", "Milk"));
        Assert.ThrowsAny<ArgumentException>(() => _milk.Translate("en", new string('x', Product.MaxNameLength + 1)));
    }
}
