using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Tests.Application;

public class RecipeAutomationTests
{
    private static readonly TimeSpan TenMinutes = TimeSpan.FromMinutes(10);

    private readonly Recipe _recipe = new("Nudeln", "test", 2);
    private readonly Dictionary<Guid, ProductDto> _products = [];

    [Fact]
    public void DosingHeatingAndWaiting_NeedsNoHuman()
    {
        var pasta = AddIngredient("Nudeln", DosingKind.Granular);
        _recipe.AddStep("Nudeln zugeben", null, TimeSpan.Zero, [(pasta.Id, 200)], CookingStepKind.Dose);
        _recipe.AddStep("Kochen", null, TenMinutes, null, CookingStepKind.Heat, 100);
        _recipe.AddStep("Ziehen lassen", null, TenMinutes, null, CookingStepKind.Wait);

        Assert.Empty(Issues());
    }

    [Fact]
    public void WithoutSteps_IsNotAutomatable() => Assert.Single(Issues());

    [Theory]
    [InlineData(CookingStepKind.Manual, "Handarbeit")]
    [InlineData(CookingStepKind.Dose, "keine Zutat")]
    [InlineData(CookingStepKind.Heat, "keine Zieltemperatur")]
    [InlineData(CookingStepKind.Wait, "keine Dauer")]
    public void IncompleteStep_IsNamed(CookingStepKind kind, string reason)
    {
        _recipe.AddStep("Kochen", null, TimeSpan.Zero, null, kind);

        Assert.Contains(reason, Assert.Single(Issues()));
    }

    [Theory]
    [InlineData(null, "nicht angegeben")]
    [InlineData(DosingKind.NotDosable, "nicht dosierbar")]
    public void IngredientThatCannotBeDosed_IsNamed(DosingKind? dosing, string reason)
    {
        var onion = AddIngredient("Zwiebel", dosing);
        _recipe.AddStep("Zwiebel zugeben", null, TimeSpan.Zero, [(onion.Id, 200)], CookingStepKind.Dose);

        Assert.Contains(reason, Assert.Single(Issues()));
    }

    // Die Zutat steht im Heiz-Schritt. Eine Maschine wüsste nicht, wie sie dort in den Topf kommt.
    [Fact]
    public void IngredientOutsideOfDoseSteps_IsNamed()
    {
        var pasta = AddIngredient("Nudeln", DosingKind.Granular);
        _recipe.AddStep("Etwas zugeben", null, TimeSpan.Zero, [(pasta.Id, 50)], CookingStepKind.Dose);
        _recipe.AddStep("Kochen", null, TenMinutes, [(pasta.Id, 150)], CookingStepKind.Heat, 100);

        Assert.Contains("50 von 200", Assert.Single(Issues()));
    }

    [Fact]
    public void Pinch_IsTooVague()
    {
        var salt = AddIngredient("Salz", DosingKind.Granular, 1, MeasuringUnit.Pinch);
        _recipe.AddStep("Salzen", null, TimeSpan.Zero, [(salt.Id, 1)], CookingStepKind.Dose);

        Assert.Contains("geschätzt", Assert.Single(Issues()));
    }

    [Theory]
    [InlineData(29)]
    [InlineData(251)]
    public void ImpossibleTemperature_Throws(int temperature) =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _recipe.AddStep("Kochen", null, TenMinutes, null, CookingStepKind.Heat, temperature));

    [Fact]
    public void TemperatureWithoutHeating_Throws() =>
        Assert.Throws<ArgumentException>(() => _recipe.AddStep("Warten", null, TenMinutes, null, CookingStepKind.Wait, 100));

    [Fact]
    public void UndefinedKind_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => _recipe.AddStep("Warten", null, TenMinutes, null, (CookingStepKind)99));

    private IReadOnlyList<string> Issues() => RecipeAutomation.FindIssues(_recipe, _products);

    private Ingredient AddIngredient(string name, DosingKind? dosing, decimal amount = 200, MeasuringUnit unit = MeasuringUnit.Gram)
    {
        var product = new ProductDto(Guid.NewGuid(), name, MeasuringUnit.Gram, ProductOrigin.UserCreated, false, null, DateTime.UtcNow,
            new FoodDetailsDto(FoodCategory.Other, DietType.Vegan, [], dosing), null, null, null, [], null, false);
        _products[product.Id] = product;
        return _recipe.AddIngredient(product.Id, amount, unit);
    }
}
