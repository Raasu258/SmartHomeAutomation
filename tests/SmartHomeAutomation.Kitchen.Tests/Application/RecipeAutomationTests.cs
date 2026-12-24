using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Tests.Application;

public class RecipeAutomationTests
{
    private readonly Recipe _recipe = new("Nudeln", "test", 2);
    private readonly Dictionary<Guid, ProductDto> _products = [];

    [Fact]
    public void DosingHeatingAndWaiting_NeedsNoHuman()
    {
        var pasta = AddIngredient("Nudeln", DosingKind.Granular);

        Assert.Empty(Issues(Dose(pasta, 200), new(MachineStepKind.Heat, TargetTemperature: 100), new(MachineStepKind.Wait, Seconds: 60)));
    }

    [Fact]
    public void ManualStep_IsNamed() =>
        Assert.Contains("Schritt 1 ist Handarbeit: Anrichten", Assert.Single(Issues(new MachineStepInput(MachineStepKind.Manual, Instruction: "Anrichten"))));

    [Theory]
    [InlineData(null, "nicht angegeben")]
    [InlineData(DosingKind.NotDosable, "nicht dosierbar")]
    public void IngredientThatCannotBeDosed_IsNamed(DosingKind? dosing, string reason)
    {
        var onion = AddIngredient("Zwiebel", dosing);

        Assert.Contains(reason, Assert.Single(Issues(Dose(onion, 200))));
    }

    [Fact]
    public void ForgottenIngredient_IsNamed()
    {
        var pasta = AddIngredient("Nudeln", DosingKind.Granular);

        Assert.Contains("150 g Nudeln", Assert.Single(Issues(Dose(pasta, 50))));
    }

    // Die Mengen passen dann vielleicht gar nicht mehr zusammen, nicht einmal die Einheit.
    [Fact]
    public void OutdatedRecipe_IsNotChecked()
    {
        var pasta = AddIngredient("Nudeln", DosingKind.Granular);
        _recipe.ChangeMachineRecipe([Dose(pasta, 50)]);
        _recipe.ClearIngredients();
        _recipe.AddIngredient(pasta.ProductId, 1, MeasuringUnit.Piece);
        _recipe.StartNewRevision();

        Assert.Empty(RecipeAutomation.FindIssues(_recipe, _products));
    }

    private IReadOnlyList<string> Issues(params MachineStepInput[] steps)
    {
        _recipe.ChangeMachineRecipe(steps);
        return RecipeAutomation.FindIssues(_recipe, _products);
    }

    private static MachineStepInput Dose(Ingredient ingredient, decimal amount) =>
        new(MachineStepKind.Dose, ProductId: ingredient.ProductId, Amount: amount, Unit: ingredient.Unit);

    private Ingredient AddIngredient(string name, DosingKind? dosing)
    {
        var product = TestProducts.Food(name, MeasuringUnit.Gram, dosing);
        _products[product.Id] = product;
        return _recipe.AddIngredient(product.Id, 200, MeasuringUnit.Gram);
    }
}
