using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Tests.Domain;

public class MachineRecipeTests
{
    private readonly Recipe _recipe = new("Nudeln", "test", servings: 2);
    private readonly Ingredient _pasta;

    public MachineRecipeTests()
    {
        _pasta = _recipe.AddIngredient(Guid.NewGuid(), 200, MeasuringUnit.Gram);
        _recipe.AddStep("Kochen", null, TimeSpan.FromMinutes(10));
    }

    [Fact]
    public void Steps_AreNumberedAndLinkedToTheRecipe()
    {
        _recipe.ChangeMachineRecipe([Dose(200), new(MachineStepKind.Heat, RecipeStep: 1, TargetTemperature: 100, Seconds: 600, Power: 60)]);

        var machine = _recipe.MachineRecipe!;
        Assert.Equal(_recipe.Id, machine.RecipeId);
        Assert.Equal([1, 2], machine.Steps.Select(s => s.Order));
        Assert.Equal((1, 100, 600, 60), (machine.Steps[1].RecipeStep, machine.Steps[1].TargetTemperature, machine.Steps[1].Seconds, machine.Steps[1].Power));
    }

    // ---- Vollständigkeit: Was hier durchgeht, wird irgendwann ein Befehl an ein Gerät. ----

    public static TheoryData<string, MachineStepInput> IncompleteSteps => new()
    {
        { "Produkt", new(MachineStepKind.Dose) },
        { "Temperatur", new(MachineStepKind.Heat, Seconds: 60) },
        { "Temperatur", new(MachineStepKind.Heat, TargetTemperature: 29) },
        { "Temperatur", new(MachineStepKind.Heat, TargetTemperature: 251) },
        { "Temperatur", new(MachineStepKind.Wait, TargetTemperature: 100, Seconds: 60) },
        { "Dauer", new(MachineStepKind.Wait) },
        { "Dauer", new(MachineStepKind.Mix) },
        { "Dauer", new(MachineStepKind.Heat, TargetTemperature: 100, Seconds: -1) },
        { "Dauer", new(MachineStepKind.Manual, Instruction: "Schneiden", Seconds: 60) },
        { "Leistung", new(MachineStepKind.Heat, TargetTemperature: 100, Power: 9) },
        { "Leistung", new(MachineStepKind.Heat, TargetTemperature: 100, Power: 101) },
        { "Dauer", new(MachineStepKind.Drain, Seconds: 60) },
        { "Leistung", new(MachineStepKind.Wait, Seconds: 60, Power: 50) },
        { "was zu tun ist", new(MachineStepKind.Manual, Instruction: "  ") },
        { "Rezeptschritt 2", new(MachineStepKind.Wait, RecipeStep: 2, Seconds: 60) },   // das Rezept hat nur einen
        { "gehören zusammen", new(MachineStepKind.Manual, ProductId: Guid.NewGuid()) },
        { "keine Zutat", new(MachineStepKind.Dose, ProductId: Guid.NewGuid(), Amount: 1, Unit: MeasuringUnit.Gram) },
    };

    [Theory]
    [MemberData(nameof(IncompleteSteps))]
    public void IncompleteOrImpossibleStep_IsRejected(string reason, MachineStepInput step) =>
        Assert.Contains(reason, Assert.Throws<ArgumentException>(() => _recipe.ChangeMachineRecipe([step])).Message);

    [Fact]
    public void UndefinedKind_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => _recipe.ChangeMachineRecipe([new((MachineStepKind)99)]));

    [Fact]
    public void UndefinedUnit_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => _recipe.ChangeMachineRecipe([Dose(1, (MeasuringUnit)99)]));

    [Fact]
    public void InvalidChange_KeepsTheOldSteps()
    {
        _recipe.ChangeMachineRecipe([Dose(200)]);

        Assert.Throws<ArgumentException>(() => _recipe.ChangeMachineRecipe([Dose(100), Dose(101)]));

        Assert.Equal(200, Assert.Single(_recipe.MachineRecipe!.Steps).Amount);
    }

    // ---- Mengen: Reserviert und abgebucht wird nach dem Rezept. ----

    [Fact]
    public void AmountsMayUseAnotherUnit_ButNotMoreThanTheRecipe()
    {
        _recipe.ChangeMachineRecipe([Dose(0.15m, MeasuringUnit.Kilogram), Dose(50)]);

        var error = Assert.Throws<ArgumentException>(() => _recipe.ChangeMachineRecipe([Dose(0.15m, MeasuringUnit.Kilogram), Dose(51)]));
        Assert.Contains("1 g mehr", error.Message);
        Assert.Throws<ArgumentException>(() => _recipe.ChangeMachineRecipe([Dose(1, MeasuringUnit.Tablespoon)]));
    }

    // Im Rezept steht "eine Prise", die Maschine braucht eine Zahl.
    [Fact]
    public void Pinch_BecomesAnExactAmount()
    {
        var salt = _recipe.AddIngredient(Guid.NewGuid(), 1, MeasuringUnit.Pinch);

        _recipe.ChangeMachineRecipe([Dose(200), new(MachineStepKind.Dose, ProductId: salt.ProductId, Amount: 0.5m, Unit: MeasuringUnit.Gram)]);

        Assert.Empty(_recipe.MachineRecipe!.FindUnused(_recipe));
        Assert.Throws<ArgumentException>(() =>
            _recipe.ChangeMachineRecipe([new(MachineStepKind.Dose, ProductId: salt.ProductId, Amount: 1, Unit: MeasuringUnit.Pinch)]));
    }

    [Fact]
    public void Unused_IsWhatNoStepMentions()
    {
        var cheese = _recipe.AddIngredient(Guid.NewGuid(), 30, MeasuringUnit.Gram);
        _recipe.ChangeMachineRecipe([Dose(150)]);

        Assert.Equal([(_pasta.ProductId, 50m), (cheese.ProductId, 30m)],
            _recipe.MachineRecipe!.FindUnused(_recipe).Select(rest => (rest.ProductId, rest.Amount)));
    }

    // ---- Verbindung zum Rezept ----

    [Fact]
    public void ChangedRecipe_MakesItOutdated_UntilItIsSavedAgain()
    {
        _recipe.ChangeMachineRecipe([Dose(200)]);
        Assert.False(_recipe.MachineRecipe!.IsOutdated(_recipe));

        _recipe.StartNewRevision();
        Assert.True(_recipe.MachineRecipe.IsOutdated(_recipe));

        _recipe.ChangeMachineRecipe([Dose(200)]);
        Assert.False(_recipe.MachineRecipe.IsOutdated(_recipe));
    }

    private MachineStepInput Dose(decimal amount, MeasuringUnit unit = MeasuringUnit.Gram) =>
        new(MachineStepKind.Dose, ProductId: _pasta.ProductId, Amount: amount, Unit: unit);
}
