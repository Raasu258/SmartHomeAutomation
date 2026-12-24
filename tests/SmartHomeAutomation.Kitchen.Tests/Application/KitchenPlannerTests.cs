using System.Reflection;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application.Cooking;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Tests.Application;

public class KitchenPlannerTests
{
    private static readonly TimeSpan TenMinutes = TimeSpan.FromMinutes(10);

    private readonly Dictionary<Guid, ProductDto> _products = [];
    private readonly List<Station> _stations = [];
    private readonly Recipe _recipe = new("Nudeln", "test", servings: 2);

    [Fact]
    public void FullKitchen_NeedsNobody_AndMovesThePotOnlyWhenNecessary()
    {
        var pasta = AddIngredient("Nudeln", 200, MeasuringUnit.Gram);
        _recipe.ChangeMachineRecipe(
        [
            Dose(pasta, 200),
            Heat(100, 600, power: 60),
            Heat(80, 600),   // bleibt auf dem Herd
            new(MachineStepKind.Wait, Seconds: 600),
            new(MachineStepKind.Mix, Seconds: 30),
        ]);
        var doser = AddDoser(pasta);
        var transporter = Add("Schiene", StationKind.Transporter);
        var hob = Add("Herd", StationKind.Hob);
        var mixer = Add("Rührer", StationKind.Mixer);
        var serving = Add("Ausgabe", StationKind.Serving);

        var plan = Plan();

        Assert.Equal(
            [
                (transporter.Id, StationAction.TakePot, null),
                (transporter.Id, StationAction.MovePot, doser.Id),
                (doser.Id, StationAction.Dose, null),
                (transporter.Id, StationAction.MovePot, hob.Id),
                (hob.Id, StationAction.Heat, null),
                (hob.Id, StationAction.Heat, null),
                (transporter.Id, StationAction.MovePot, mixer.Id),
                (mixer.Id, StationAction.Mix, null),
                (transporter.Id, StationAction.MovePot, serving.Id),
            ],
            plan.OfType<UseStation>().Select(s => (s.StationId, s.Command.Action, s.Command.TargetStationId)));
        Assert.Equal(TenMinutes, Assert.Single(plan.OfType<WaitTime>()).Duration);
        Assert.Empty(plan.OfType<AskPerson>());

        var heat = plan.OfType<UseStation>().First(s => s.Command.Action == StationAction.Heat).Command;
        Assert.Equal((100, 600, 60), (heat.TargetTemperature, heat.Seconds, heat.Power));
    }

    // Damit man in der Checkliste sieht, wozu ein Punkt gehört. Auch der Weg dorthin zählt schon zum Schritt.
    [Fact]
    public void ChecklistItems_KnowTheirRecipeStep()
    {
        _recipe.AddStep("Wasser kochen", null, TenMinutes);
        _recipe.ChangeMachineRecipe([Heat(100, 0) with { RecipeStep = 1 }, new(MachineStepKind.Manual, Instruction: "Probieren")]);
        Add("Herd", StationKind.Hob);

        Assert.Equal(["Wasser kochen", "Wasser kochen", null], Plan().Select(s => s.Section.Step));
    }

    // Rezept für 2, gekocht für 3. Das Rezept sagt Kilogramm, der Dosierer rechnet in Gramm.
    [Fact]
    public void Amounts_AreScaledToServings_AndConvertedToTheUnitOfTheDoser()
    {
        var pasta = AddIngredient("Nudeln", 0.2m, MeasuringUnit.Kilogram, defaultUnit: MeasuringUnit.Gram);
        _recipe.ChangeMachineRecipe([Dose(pasta, 0.2m)]);
        AddDoser(pasta);

        Assert.Equal(300, Assert.Single(Plan(servings: 3).OfType<UseStation>()).Command.Amount);
    }

    // Die leere Küche ist der Anfang: Alles geht, nur eben von Hand.
    [Fact]
    public void EmptyKitchen_AsksAPersonForEverything()
    {
        var pasta = AddIngredient("Nudeln", 200, MeasuringUnit.Gram);
        _recipe.ChangeMachineRecipe(
        [
            Dose(pasta, 200),
            Heat(100, 600, power: 60),
            new(MachineStepKind.Mix, Seconds: 90),
            new(MachineStepKind.Manual, Instruction: "Schön anrichten"),
        ]);

        var plan = Plan();

        Assert.All(plan, step => Assert.IsType<AskPerson>(step));
        Assert.Equal(
            ["Von Hand zugeben: 200 g Nudeln", "Auf 100 °C erhitzen, 10 min halten, 60 % Leistung", "1:30 min rühren", "Schön anrichten"],
            plan.Select(s => s.Text));
    }

    // Ohne Maschinenrezept rührt sich keine Station, auch wenn alle da sind.
    [Fact]
    public void WithoutMachineRecipe_TheRecipeItselfIsTheChecklist()
    {
        var pasta = AddIngredient("Nudeln", 200, MeasuringUnit.Gram);
        AddIngredient("Käse", 30, MeasuringUnit.Gram);
        _recipe.AddStep("Kochen", "Ab und zu umrühren", TenMinutes, [(pasta.Id, 200)]);
        AddDoser(pasta);
        Add("Herd", StationKind.Hob);
        Add("Schiene", StationKind.Transporter);

        var plan = Plan(servings: 4);

        Assert.All(plan, step => Assert.IsType<AskPerson>(step));
        Assert.Equal(
            ["Bereitlegen, kein Schritt gibt es zu: 60 g Käse", "Kochen (400 g Nudeln, 10 min). Ab und zu umrühren"],
            plan.Select(s => s.Text));
    }

    [Fact]
    public void WithoutTransporter_APersonMovesThePot()
    {
        _recipe.ChangeMachineRecipe([Heat(100, 600)]);
        Add("Herd", StationKind.Hob);

        Assert.Collection(Plan(),
            step => Assert.Equal("Topf zu 'Herd' stellen", Assert.IsType<AskPerson>(step).Text),
            step => Assert.IsType<UseStation>(step));
    }

    // Ohne Dichte weiß niemand, wie viel Gramm ein Esslöffel ist.
    [Fact]
    public void AmountTheDoserCannotMeasure_IsAddedByHand()
    {
        var salt = AddIngredient("Salz", 1, MeasuringUnit.Tablespoon, defaultUnit: MeasuringUnit.Gram);
        _recipe.ChangeMachineRecipe([Dose(salt, 1)]);
        AddDoser(salt);

        Assert.Contains("Salz", Assert.IsType<AskPerson>(Assert.Single(Plan())).Text);
    }

    [Fact]
    public void IngredientNoStepMentions_IsNotForgotten()
    {
        AddIngredient("Käse", 30, MeasuringUnit.Gram);
        _recipe.ChangeMachineRecipe([Heat(100, 600)]);

        Assert.Contains("30 g Käse", Plan()[0].Text);
    }

    [Fact]
    public void Problems_NameEveryStationThatIsNotReady()
    {
        var pasta = AddIngredient("Nudeln", 200, MeasuringUnit.Gram);
        _recipe.ChangeMachineRecipe([Dose(pasta, 100), Dose(pasta, 100), Heat(100, 600), new(MachineStepKind.Mix, Seconds: 600)]);
        var doser = AddDoser(pasta);
        var mixer = Add("Rührer", StationKind.Mixer);
        Add("Herd", StationKind.Hob);

        // 150 reichen für jeden Schritt einzeln, aber nicht für beide zusammen.
        var problems = KitchenPlanner.FindProblems(Plan(), _stations, id =>
            id == doser.Id ? new StationState(Level: 150) : id == mixer.Id ? new StationState(Error: "klemmt") : null);

        Assert.Equal(3, problems.Count);
        Assert.Contains(problems, p => p.Contains("150 von 200"));
        Assert.Contains(problems, p => p.Contains("klemmt"));
        Assert.Contains(problems, p => p.Contains("'Herd' meldet sich nicht"));
    }

    [Fact]
    public void Water_ComesFromTheMains_AndNeedsPressure()
    {
        var water = AddIngredient("Wasser", 1000, MeasuringUnit.Milliliter);
        _recipe.ChangeMachineRecipe([Dose(water, 1000)]);
        var tap = Add("Wasser", StationKind.Water, water.ProductId);

        var plan = Plan();

        Assert.Equal((tap.Id, 1000m), plan.OfType<UseStation>().Select(s => (s.StationId, s.Command.Amount!.Value)).Single());
        Assert.Empty(KitchenPlanner.FindProblems(plan, _stations, _ => new StationState(Pressure: 3)));
        Assert.Contains("keinen Wasserdruck", Assert.Single(KitchenPlanner.FindProblems(plan, _stations, _ => new StationState(Pressure: 0))));
    }

    // ---- Hilfen ----

    private static MachineStepInput Dose(Ingredient ingredient, decimal amount) =>
        new(MachineStepKind.Dose, ProductId: ingredient.ProductId, Amount: amount, Unit: ingredient.Unit);

    private static MachineStepInput Heat(int temperature, int seconds, int? power = null) =>
        new(MachineStepKind.Heat, TargetTemperature: temperature, Seconds: seconds, Power: power);

    private IReadOnlyList<PlannedStep> Plan(int servings = 2)
    {
        var job = new Job("Abendessen", DateTime.UtcNow);
        // Die Navigation Recipe füllt sonst EF beim Laden.
        typeof(JobItem).GetProperty(nameof(JobItem.Recipe), BindingFlags.Public | BindingFlags.Instance)!
            .SetValue(job.AddRecipe(_recipe.Id, servings), _recipe);
        return KitchenPlanner.Plan(job, _stations, _products);
    }

    private Ingredient AddIngredient(string name, decimal amount, MeasuringUnit unit, MeasuringUnit? defaultUnit = null)
    {
        var id = Guid.NewGuid();
        _products[id] = TestProducts.Food(name, defaultUnit ?? unit, DosingKind.Granular) with { Id = id };
        return _recipe.AddIngredient(id, amount, unit);
    }

    private Station AddDoser(Ingredient ingredient) => Add("Dosierer", StationKind.Doser, ingredient.ProductId);

    private Station Add(string name, StationKind kind, Guid? productId = null)
    {
        var station = new Station(name, kind, new Placement(0, 0, 0, 0, 1, 1, 1), productId: productId,
            capacity: kind == StationKind.Doser ? 5000 : null);
        _stations.Add(station);
        return station;
    }
}
