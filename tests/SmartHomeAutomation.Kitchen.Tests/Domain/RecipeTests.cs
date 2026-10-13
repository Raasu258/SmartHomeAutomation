using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Tests.Domain;

public class RecipeTests
{
    private static Recipe NewRecipe() => new("Pasta", "muster", servings: 2);

    [Fact]
    public void Constructor_TrimsTexts()
    {
        var recipe = new Recipe("  Pasta ", " muster ", 2, "  ");

        Assert.Equal("Pasta", recipe.Name);
        Assert.Equal("muster", recipe.Creator);
        Assert.Null(recipe.Description);   // nur Leerzeichen = keine Beschreibung
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Servings_NotPositive_Throws(int servings) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Recipe("Pasta", "muster", servings));

    [Fact]
    public void Image_EmptyGuid_Throws() =>
        // Kein Bild = null. Guid.Empty ist fast immer ein Fehler im Aufrufer.
        Assert.Throws<ArgumentException>(() => new Recipe("Pasta", "muster", 2).ChangeImage(Guid.Empty));

    [Fact]
    public void AddIngredient_AmountZero_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => NewRecipe().AddIngredient(Guid.NewGuid(), 0, MeasuringUnit.Gram));

    [Theory]
    [InlineData("0.0004")]        // DB (numeric(10,3)) würde auf 0 runden
    [InlineData("1.2345")]        // vierte Nachkommastelle ginge verloren
    [InlineData("10000000")]      // passt nicht in numeric(10,3) → vorher ein 500er
    public void AddIngredient_AmountNotStorable_Throws(string amount) =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NewRecipe().AddIngredient(Guid.NewGuid(), decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), MeasuringUnit.Gram));

    [Fact]
    public void AddIngredient_ThreeDecimals_IsAllowed() =>
        Assert.Equal(0.125m, NewRecipe().AddIngredient(Guid.NewGuid(), 0.125m, MeasuringUnit.Kilogram).Amount);

    [Fact]
    public void AddIngredient_UndefinedUnit_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => NewRecipe().AddIngredient(Guid.NewGuid(), 1, (MeasuringUnit)99));

    [Fact]
    public void AddIngredient_EmptyProductId_Throws() =>
        Assert.Throws<ArgumentException>(() => NewRecipe().AddIngredient(Guid.Empty, 100, MeasuringUnit.Gram));

    [Fact]
    public void AddStep_NumbersStepsInInsertionOrder()
    {
        var recipe = NewRecipe();

        recipe.AddStep("Wasser kochen", null, TimeSpan.FromMinutes(5));
        recipe.AddStep("Nudeln rein", null, TimeSpan.FromMinutes(10));

        Assert.Equal([1, 2], recipe.CookingSteps.Select(s => s.Order));
    }

    [Fact]
    public void CookingTime_IsSumOfStepDurations()
    {
        var recipe = NewRecipe();
        recipe.AddStep("Wasser kochen", null, TimeSpan.FromMinutes(5));
        recipe.AddStep("Nudeln kochen", null, TimeSpan.FromMinutes(11));

        Assert.Equal(TimeSpan.FromMinutes(16), recipe.CookingTime);
    }

    [Fact]
    public void AddStep_NegativeDuration_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => NewRecipe().AddStep("Kochen", null, TimeSpan.FromMinutes(-1)));

    // ---------- Zutatenmengen über Schritte hinweg ----------

    [Fact]
    public void AddStep_UsingExactlyTheWholeAmountAcrossSteps_IsAllowed()
    {
        var recipe = NewRecipe();
        var flour = recipe.AddIngredient(Guid.NewGuid(), 300, MeasuringUnit.Gram);

        recipe.AddStep("Teig", null, TimeSpan.FromMinutes(5), [(flour.Id, 200m)]);
        recipe.AddStep("Bestäuben", null, TimeSpan.FromMinutes(1), [(flour.Id, 100m)]);

        Assert.Equal(300m, recipe.CookingSteps.SelectMany(s => s.UsedIngredients).Sum(u => u.Amount));
    }

    [Fact]
    public void AddStep_UsingMoreThanAvailableAcrossSteps_Throws()
    {
        var recipe = NewRecipe();
        var flour = recipe.AddIngredient(Guid.NewGuid(), 300, MeasuringUnit.Gram);
        recipe.AddStep("Teig", null, TimeSpan.FromMinutes(5), [(flour.Id, 200m)]);

        var ex = Assert.Throws<ArgumentException>(() =>
            recipe.AddStep("Bestäuben", null, TimeSpan.FromMinutes(1), [(flour.Id, 101m)]));

        Assert.Contains("vorhanden sind nur 300", ex.Message);
    }

    [Fact]
    public void AddStep_FailingStep_IsNotAdded()
    {
        // Ein Schritt wird erst am Ende angehängt. Scheitert die zweite Zutat, bleibt auch die erste nicht verplant.
        var recipe = NewRecipe();
        var pasta = recipe.AddIngredient(Guid.NewGuid(), 200, MeasuringUnit.Gram);
        var salt = recipe.AddIngredient(Guid.NewGuid(), 1, MeasuringUnit.Teaspoon);

        Assert.Throws<ArgumentException>(() =>
            recipe.AddStep("Kochen", null, TimeSpan.FromMinutes(10), [(pasta.Id, 200m), (salt.Id, 5m)]));

        Assert.Empty(recipe.CookingSteps);
        recipe.AddStep("Kochen", null, TimeSpan.FromMinutes(10), [(pasta.Id, 200m)]);   // die 200 g sind noch frei
    }

    [Fact]
    public void AddStep_IngredientOfOtherRecipe_Throws() =>
        Assert.Throws<ArgumentException>(() =>
            NewRecipe().AddStep("Kochen", null, TimeSpan.Zero, [(Guid.NewGuid(), 1m)]));

    [Fact]
    public void AddStep_SameIngredientTwiceInOneStep_Throws()
    {
        var recipe = NewRecipe();
        var pasta = recipe.AddIngredient(Guid.NewGuid(), 200, MeasuringUnit.Gram);

        Assert.Throws<ArgumentException>(() =>
            recipe.AddStep("Kochen", null, TimeSpan.Zero, [(pasta.Id, 50m), (pasta.Id, 50m)]));
    }

    // ---------- Entfernen ----------

    [Fact]
    public void RemoveIngredient_AlsoRemovesItFromSteps()
    {
        var recipe = NewRecipe();
        var pasta = recipe.AddIngredient(Guid.NewGuid(), 200, MeasuringUnit.Gram);
        var cheese = recipe.AddIngredient(Guid.NewGuid(), 40, MeasuringUnit.Gram);
        recipe.AddStep("Anrichten", null, TimeSpan.Zero, [(pasta.Id, 200m), (cheese.Id, 40m)]);

        Assert.True(recipe.RemoveIngredient(cheese.Id));

        Assert.Equal([pasta.Id], recipe.Ingredients.Select(i => i.Id));
        Assert.Equal([pasta.Id], recipe.CookingSteps.Single().UsedIngredients.Select(u => u.IngredientId));
    }

    [Fact]
    public void RemoveIngredient_Unknown_ReturnsFalse() =>
        Assert.False(NewRecipe().RemoveIngredient(Guid.NewGuid()));

    [Fact]
    public void ClearIngredients_LeavesStepsButWithoutUsages()
    {
        var recipe = NewRecipe();
        var pasta = recipe.AddIngredient(Guid.NewGuid(), 200, MeasuringUnit.Gram);
        recipe.AddStep("Kochen", null, TimeSpan.FromMinutes(10), [(pasta.Id, 200m)]);

        recipe.ClearIngredients();

        Assert.Empty(recipe.Ingredients);
        Assert.Empty(recipe.CookingSteps.Single().UsedIngredients);
    }
}
