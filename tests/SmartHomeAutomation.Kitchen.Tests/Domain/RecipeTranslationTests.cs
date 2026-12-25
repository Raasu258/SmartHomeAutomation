using System.Globalization;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Domain;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Tests.Domain;

public class RecipeTranslationTests
{
    private readonly Recipe _recipe = new("Haferbrei", "test", servings: 1, "Einfach.");

    public RecipeTranslationTests()
    {
        _recipe.AddIngredient(Guid.NewGuid(), 80, MeasuringUnit.Gram, "zart");
        _recipe.AddStep("Umrühren", "Langsam.", TimeSpan.Zero);
        _recipe.AddStep("Umrühren", null, TimeSpan.Zero);
        _recipe.ChangeMachineRecipe([new MachineStepInput(MachineStepKind.Manual, Instruction: "Auf den Teller")]);
    }

    [Fact]
    public void Texts_AreEverythingToTranslate_EachOnce() =>
        Assert.Equal(["Haferbrei", "Einfach.", "zart", "Umrühren", "Langsam.", "Auf den Teller"], _recipe.Texts());

    [Theory]
    [InlineData("en", "Porridge", "Einfach.")]   // nur der Name ist übersetzt
    [InlineData("de", "Haferbrei", "Einfach.")]
    public void Translate_FollowsTheLanguage_AndFallsBackToTheOriginal(string language, string name, string description)
    {
        _recipe.ChangeTranslations(English(("Haferbrei", " Porridge "), ("Einfach.", " ")));

        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
            Assert.Equal((name, description), (_recipe.DisplayName, _recipe.Translate(_recipe.Description)));
            Assert.Null(_recipe.Translate(null));
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }

    // Beim Speichern werden alle Schritte neu angelegt. Nur der geänderte Satz darf seine Übersetzung verlieren.
    [Fact]
    public void EditingTheRecipe_KeepsEveryTranslationThatStillFits()
    {
        _recipe.ChangeTranslations(English(("Haferbrei", "Porridge"), ("Umrühren", "Stir"), ("Langsam.", "Slowly.")));

        _recipe.ClearSteps();
        _recipe.AddStep("Umrühren", "Ganz langsam.", TimeSpan.Zero);

        Assert.Equal(new() { ["Haferbrei"] = "Porridge", ["Umrühren"] = "Stir" }, _recipe.CurrentTranslations()["en"]);
    }

    [Fact]
    public void Translating_IsNoNewRevision_SoTheMachineRecipeStaysValid()
    {
        _recipe.ChangeTranslations(English(("Haferbrei", "Porridge")));

        Assert.False(_recipe.MachineRecipe!.IsOutdated(_recipe));
    }

    [Fact]
    public void UnknownTextLanguageOrTooLong_Throws_AndKeepsTheOldTranslations()
    {
        _recipe.ChangeTranslations(English(("Haferbrei", "Porridge")));

        Assert.Throws<ArgumentException>(() => _recipe.ChangeTranslations(English(("Gibt es nicht", "Nope"))));
        Assert.Throws<ArgumentException>(() => _recipe.ChangeTranslations(new Dictionary<string, Dictionary<string, string>> { ["xx"] = [] }));
        Assert.ThrowsAny<ArgumentException>(() => _recipe.ChangeTranslations(English(("Haferbrei", new string('x', Recipe.MaxTranslationLength + 1)))));

        Assert.Equal("Porridge", _recipe.Translations!.Find("en", "Haferbrei"));
    }

    [Fact]
    public void Json_KeepsEverything()
    {
        _recipe.ChangeTranslations(English(("Umrühren", "Stir \"gently\"\nfor a while")));

        Assert.Equal("Stir \"gently\"\nfor a while", RecipeTranslations.FromJson(_recipe.Translations!.ToJson()).Find("en", "Umrühren"));
    }

    private static Dictionary<string, Dictionary<string, string>> English(params (string Original, string Translation)[] texts) =>
        new() { ["en"] = texts.ToDictionary(t => t.Original, t => t.Translation) };
}
