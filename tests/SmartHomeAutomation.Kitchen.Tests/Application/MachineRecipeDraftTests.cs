using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Tests.Application;

public class MachineRecipeDraftTests
{
    private readonly Recipe _recipe = new("Nudeln", "test", 2);
    private readonly Dictionary<Guid, ProductDto> _products = [];

    [Theory]
    [InlineData("Wasser aufkochen", MachineStepKind.Heat, 100, 0)]      // aufheizen bis es kocht, nicht 10 Minuten halten
    [InlineData("Bring the water to a boil", MachineStepKind.Heat, 100, 0)]
    [InlineData("Nudeln kochen", MachineStepKind.Heat, 100, 600)]
    [InlineData("Simmer", MachineStepKind.Heat, 95, 600)]
    [InlineData("Auf 65 °C erwärmen", MachineStepKind.Heat, 65, 600)]
    [InlineData("Sauce erhitzen", MachineStepKind.Heat, null, 600)]     // wie heiß, steht nicht da: nicht raten
    [InlineData("Gut verrühren", MachineStepKind.Mix, null, 600)]
    [InlineData("Quellen lassen", MachineStepKind.Wait, null, 600)]
    [InlineData("Drain the pasta", MachineStepKind.Drain, null, 0)]
    [InlineData("Bei 180 °C backen", MachineStepKind.Manual, null, 0)]  // einen Ofen gibt es nicht
    [InlineData("Kochsahne bereitstellen", MachineStepKind.Manual, null, 0)]
    public void StepText_IsRecognized(string name, MachineStepKind kind, int? temperature, int seconds)
    {
        _recipe.AddStep(name, null, TimeSpan.FromMinutes(10));

        var step = Assert.Single(Draft());

        Assert.Equal((kind, temperature, seconds, 1), (step.Kind, step.TargetTemperature, step.Seconds, step.RecipeStep));
    }

    [Fact]
    public void Description_HelpsWhenTheNameSaysNothing()
    {
        _recipe.AddStep("Schritt 1", "Alles 10 Minuten köcheln.", TimeSpan.FromMinutes(10));

        Assert.Equal(MachineStepKind.Heat, Assert.Single(Draft()).Kind);
    }

    [Fact]
    public void Ingredients_ComeFirst_AndOnlyDosableOnesAreDosed()
    {
        var pasta = AddIngredient(DosingKind.Granular, MeasuringUnit.Gram);
        var onion = AddIngredient(DosingKind.NotDosable, MeasuringUnit.Gram);
        var salt = AddIngredient(DosingKind.Granular, MeasuringUnit.Pinch);
        _recipe.AddStep("Alles kochen", null, TimeSpan.FromMinutes(10), [(salt.Id, 1), (onion.Id, 1), (pasta.Id, 1)]);

        Assert.Equal(
            [(MachineStepKind.Dose, pasta.ProductId), (MachineStepKind.Manual, onion.ProductId), (MachineStepKind.Manual, salt.ProductId), (MachineStepKind.Heat, null)],
            Draft().Select(s => (s.Kind, s.ProductId)));
    }

    [Fact]
    public void PouringOff_IsAStepOfItsOwn()
    {
        var sauce = AddIngredient(DosingKind.Liquid, MeasuringUnit.Milliliter);
        _recipe.AddStep("Nudeln kochen und abgießen", null, TimeSpan.FromMinutes(10));
        _recipe.AddStep("Sauce zugeben", "Vorher das Wasser abgießen.", TimeSpan.FromMinutes(1), [(sauce.Id, 1)]);

        Assert.Equal([MachineStepKind.Heat, MachineStepKind.Drain, MachineStepKind.Drain, MachineStepKind.Dose], Draft().Select(s => s.Kind));
    }

    // "Nudeln zugeben" ist mit dem Dosieren erledigt und braucht nicht noch einen Schritt Handarbeit.
    [Fact]
    public void AddingIngredients_IsOnlyDosing()
    {
        var pasta = AddIngredient(DosingKind.Granular, MeasuringUnit.Gram);
        _recipe.AddStep("Nudeln zugeben", null, TimeSpan.Zero, [(pasta.Id, 1)]);

        Assert.Equal(MachineStepKind.Dose, Assert.Single(Draft()).Kind);
    }

    private IReadOnlyList<MachineStepInput> Draft() => MachineRecipeDraft.Create(_recipe, _products);

    private Ingredient AddIngredient(DosingKind dosing, MeasuringUnit unit)
    {
        var id = Guid.NewGuid();
        _products[id] = TestProducts.Food("Zutat", MeasuringUnit.Gram, dosing) with { Id = id };
        return _recipe.AddIngredient(id, 1, unit);
    }
}
