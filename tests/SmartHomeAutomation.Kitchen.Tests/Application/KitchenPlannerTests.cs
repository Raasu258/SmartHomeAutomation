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
        _recipe.AddStep("Nudeln zugeben", null, TimeSpan.Zero, [(pasta.Id, 200)], CookingStepKind.Dose);
        _recipe.AddStep("Kochen", null, TenMinutes, null, CookingStepKind.Heat, 100);
        _recipe.AddStep("Weiterkochen", null, TenMinutes, null, CookingStepKind.Heat, 80);   // bleibt auf dem Herd
        _recipe.AddStep("Ruhen", null, TenMinutes, null, CookingStepKind.Wait);
        _recipe.AddStep("Rühren", null, TenMinutes, null, CookingStepKind.Mix);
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
        Assert.Equal((100, 600), (heat.TargetTemperature, heat.Seconds));
    }

    // Rezept für 2, gekocht für 3. Das Rezept sagt Kilogramm, der Dosierer rechnet in Gramm.
    [Fact]
    public void Amounts_AreScaledToServings_AndConvertedToTheUnitOfTheDoser()
    {
        var pasta = AddIngredient("Nudeln", 0.2m, MeasuringUnit.Kilogram, defaultUnit: MeasuringUnit.Gram);
        _recipe.AddStep("Nudeln zugeben", null, TimeSpan.Zero, [(pasta.Id, 0.2m)], CookingStepKind.Dose);
        AddDoser(pasta);

        Assert.Equal(300, Assert.Single(Plan(servings: 3).OfType<UseStation>()).Command.Amount);
    }

    // Die leere Küche ist der Anfang: Alles geht, nur eben von Hand.
    [Fact]
    public void EmptyKitchen_AsksAPersonForEverything()
    {
        var pasta = AddIngredient("Nudeln", 200, MeasuringUnit.Gram);
        _recipe.AddStep("Nudeln zugeben", null, TimeSpan.Zero, [(pasta.Id, 200)], CookingStepKind.Dose);
        _recipe.AddStep("Kochen", null, TenMinutes, null, CookingStepKind.Heat, 100);
        _recipe.AddStep("Anrichten", "Schön bitte", TimeSpan.Zero);

        var plan = Plan();

        Assert.All(plan, step => Assert.IsType<AskPerson>(step));
        Assert.Equal(["Von Hand zugeben: 200 g Nudeln", "Kochen: 100 °C, 10 min", "Anrichten. Schön bitte"], plan.Select(s => s.Text));
    }

    [Fact]
    public void WithoutTransporter_APersonMovesThePot()
    {
        _recipe.AddStep("Kochen", null, TenMinutes, null, CookingStepKind.Heat, 100);
        Add("Herd", StationKind.Hob);

        Assert.Collection(Plan(),
            step => Assert.Equal("Topf zu 'Herd' stellen", Assert.IsType<AskPerson>(step).Text),
            step => Assert.IsType<UseStation>(step));
    }

    // Ohne Dichte weiß niemand, wie viel Gramm ein Esslöffel ist. Und eine Prise ist gar keine Menge.
    [Theory]
    [InlineData(MeasuringUnit.Tablespoon)]
    [InlineData(MeasuringUnit.Pinch)]
    public void AmountTheDoserCannotMeasure_IsAddedByHand(MeasuringUnit unit)
    {
        var salt = AddIngredient("Salz", 1, unit, defaultUnit: MeasuringUnit.Gram);
        _recipe.AddStep("Salzen", null, TimeSpan.Zero, [(salt.Id, 1)], CookingStepKind.Dose);
        AddDoser(salt);

        Assert.Contains("Salz", Assert.IsType<AskPerson>(Assert.Single(Plan())).Text);
    }

    [Fact]
    public void IngredientNoStepMentions_IsNotForgotten()
    {
        AddIngredient("Käse", 30, MeasuringUnit.Gram);
        _recipe.AddStep("Kochen", null, TenMinutes, null, CookingStepKind.Heat, 100);

        Assert.Contains("30 g Käse", Plan()[0].Text);
    }

    [Fact]
    public void Problems_NameEveryStationThatIsNotReady()
    {
        var pasta = AddIngredient("Nudeln", 200, MeasuringUnit.Gram);
        _recipe.AddStep("Nudeln zugeben", null, TimeSpan.Zero, [(pasta.Id, 100)], CookingStepKind.Dose);
        _recipe.AddStep("Mehr Nudeln", null, TimeSpan.Zero, [(pasta.Id, 100)], CookingStepKind.Dose);
        _recipe.AddStep("Kochen", null, TenMinutes, null, CookingStepKind.Heat, 100);
        _recipe.AddStep("Rühren", null, TenMinutes, null, CookingStepKind.Mix);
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

    // ---- Hilfen ----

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
        _products[id] = new ProductDto(id, name, defaultUnit ?? unit, ProductOrigin.UserCreated, false, null, DateTime.UtcNow,
            new FoodDetailsDto(FoodCategory.Other, DietType.Vegan, [], DosingKind.Granular), null, null, null, [], null, false);
        return _recipe.AddIngredient(id, amount, unit);
    }

    private Station AddDoser(Ingredient ingredient) => Add("Dosierer", StationKind.Doser, ingredient.ProductId);

    private Station Add(string name, StationKind kind, Guid? productId = null)
    {
        var station = new Station(name, kind, new Placement(0, 0, 0, 0, 1, 1, 1), productId: productId);
        _stations.Add(station);
        return station;
    }
}
