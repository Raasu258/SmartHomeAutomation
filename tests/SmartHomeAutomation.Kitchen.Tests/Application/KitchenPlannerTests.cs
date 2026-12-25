using System.Reflection;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application.Cooking;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;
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
        var problems = KitchenPlanner.FindProblems(Plan(), _stations, _products, id =>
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
        Assert.Empty(KitchenPlanner.FindProblems(plan, _stations, _products, _ => new StationState(Pressure: 3)));
        Assert.Contains("keinen Wasserdruck", Assert.Single(KitchenPlanner.FindProblems(plan, _stations, _products, _ => new StationState(Pressure: 0))));
    }

    // Der Topf bleibt auf dem Herd, die Zutat kommt zu ihm.
    [Fact]
    public void IngredientFromAStorage_ComesInABox()
    {
        var cheese = AddIngredient("Käse", 0.1m, MeasuringUnit.Kilogram, defaultUnit: MeasuringUnit.Gram);
        _recipe.ChangeMachineRecipe([Heat(80, 60), Dose(cheese, 0.1m)]);
        var belt = Add("Band", StationKind.Transporter);
        var hob = Add("Herd", StationKind.Hob);
        Add("Kleiner Kühlschrank", StationKind.Fridge).Store(cheese.ProductId, 150);
        var fridge = Add("Kühlschrank", StationKind.Fridge);
        fridge.Store(cheese.ProductId, 500);

        var plan = Plan();

        Assert.Empty(plan.OfType<AskPerson>());
        var commands = plan.OfType<UseStation>().TakeLast(3).ToList();
        Assert.Equal((fridge.Id, StationAction.Fetch), (commands[0].StationId, commands[0].Command.Action));   // der mit mehr
        Assert.Equal((cheese.ProductId, 100m, MeasuringUnit.Gram),
            (commands[0].Command.ProductId, commands[0].Command.Amount, commands[0].Command.Unit));
        Assert.Equal((belt.Id, StationAction.EmptyBox, fridge.Id, hob.Id),
            (commands[1].StationId, commands[1].Command.Action, commands[1].Command.FromStationId, commands[1].Command.TargetStationId));
        Assert.Equal("100 g Käse aus 'Kühlschrank' holen", commands[0].Text);
        Assert.Equal((1, 2), (commands[0].Command.BoxSlot, commands[0].Command.Slot));   // die Dose stand schon da
        Assert.Equal((fridge.Id, StationAction.Store, 1), (commands[2].StationId, commands[2].Command.Action, commands[2].Command.Slot));
    }

    // Linsensuppe bekommt ihr Salz zum Schluss. Der Topf bleibt dafür auf dem Herd, auch wenn es noch einen Dosierer gibt.
    [Fact]
    public void Seasoning_AndLiquids_ComeToThePotOnTheHob()
    {
        var (salt, water, oil) = (AddIngredient("Salz", 5, MeasuringUnit.Gram), AddIngredient("Wasser", 500, MeasuringUnit.Milliliter), AddIngredient("Öl", 10, MeasuringUnit.Milliliter));
        _recipe.ChangeMachineRecipe([Dose(water, 500), Heat(80, 60), Dose(oil, 10), Dose(salt, 5)]);
        Add("Band", StationKind.Transporter);
        AddDoser(salt);
        var hob = Add("Herd", StationKind.Hob);
        var rack = Add("Karussell", StationKind.SpiceRack);
        rack.Store(Guid.NewGuid(), 10);
        rack.Store(salt.ProductId, 100);
        var spout = Add("Auslauf", StationKind.Spout, water.ProductId);
        spout.Store(oil.ProductId, 5);

        var plan = Plan();

        Assert.Equal(hob.Id, Assert.Single(plan.OfType<UseStation>(), s => s.Command.Action == StationAction.MovePot).Command.TargetStationId);
        Assert.Equal(
            [
                (spout.Id, null, null, 500m),   // ohne Platz: aus der Leitung
                (spout.Id, oil.ProductId, 1, 10m),
                (rack.Id, salt.ProductId, 2, 5m),
            ],
            plan.OfType<UseStation>().Where(s => s.Command.Action == StationAction.Dose)
                .Select(s => (s.StationId, s.Command.ProductId, s.Command.Slot, s.Command.Amount!.Value)));
        Assert.All(plan.OfType<UseStation>().Where(s => s.Command.Action == StationAction.Dose), s => Assert.Equal(hob.Id, s.Command.TargetStationId));
        Assert.Equal("In 'Auslauf' fehlt Öl: 5 von 10 da.", Assert.Single(KitchenPlanner.FindProblems(plan, _stations, _products, _ => new StationState(Pressure: 3))));
    }

    [Fact]
    public void SpiceRack_TooFarFromTheHob_IsNotUsed()
    {
        var salt = AddIngredient("Salz", 5, MeasuringUnit.Gram);
        _recipe.ChangeMachineRecipe([Heat(80, 60), Dose(salt, 5)]);
        Add("Herd", StationKind.Hob);
        Add("Karussell", StationKind.SpiceRack, placement: new Placement(0.6, 0, 0, 0, 0.3, 0.4, 0.3)).Store(salt.ProductId, 100);

        Assert.Equal("Von Hand zugeben: 5 g Salz", Plan()[^1].Text);
    }

    // In eine Dose passt ein Kilo.
    [Fact]
    public void LargeAmounts_ComeInSeveralBoxes()
    {
        var rice = AddIngredient("Reis", 2.5m, MeasuringUnit.Kilogram, defaultUnit: MeasuringUnit.Gram);
        _recipe.ChangeMachineRecipe([Heat(80, 60), Dose(rice, 2.5m)]);
        Add("Band", StationKind.Transporter);
        Add("Herd", StationKind.Hob);
        Add("Schrank", StationKind.Cupboard).Store(rice.ProductId, 5000);

        var plan = Plan();

        Assert.Equal([1000m, 1000m, 500m], plan.OfType<UseStation>().Where(s => s.Command.Action == StationAction.Fetch).Select(s => s.Command.Amount!.Value));
        Assert.Empty(KitchenPlanner.FindProblems(plan, _stations, _products, _ => new StationState()));
    }

    [Fact]
    public void StorageWithoutABox_CannotHandOutAnything()
    {
        var rice = AddIngredient("Reis", 200, MeasuringUnit.Gram);
        _recipe.ChangeMachineRecipe([Heat(80, 60), Dose(rice, 200)]);
        Add("Band", StationKind.Transporter);
        Add("Herd", StationKind.Hob);
        var cupboard = new Station("Schrank", StationKind.Cupboard, new Placement(0, 0, 0, 0, 1, 1, 1));
        cupboard.Store(rice.ProductId, 1000);
        _stations.Add(cupboard);

        Assert.Equal("Von Hand zugeben: 200 g Reis. In 'Schrank' steht keine Dose", Assert.Single(Plan().OfType<AskPerson>()).Text);
    }

    // Voll hinunter, leer wieder hinauf.
    [Fact]
    public void HighCupboard_SendsItsBoxThroughTheLift()
    {
        var rice = AddIngredient("Reis", 200, MeasuringUnit.Gram);
        _recipe.ChangeMachineRecipe([Heat(80, 60), Dose(rice, 200)]);
        var belt = Add("Band", StationKind.Transporter, placement: new Placement(0, 0.9, 0, 0, 2, 0.05, 0.2));
        var hob = Add("Herd", StationKind.Hob);
        var cupboard = Add("Schrank", StationKind.Cupboard, placement: new Placement(-0.6, 1.7, 0, 0, 0.8, 0.6, 0.35));
        cupboard.Store(rice.ProductId, 1000);

        Assert.Contains(KitchenPlanner.FindProblems(Plan(), _stations, _products, _ => new StationState()), p => p.Contains("Einen Aufzug ans Band stellen"));

        var lift = Add("Aufzug", StationKind.Lift, placement: new Placement(-1.17, 0, 0, 0, 0.32, 2.3, 0.4));
        var plan = Plan();

        Assert.Equal(
            [
                (cupboard.Id, StationAction.Fetch, null, null),
                (lift.Id, StationAction.Carry, cupboard.Id, belt.Id),
                (belt.Id, StationAction.EmptyBox, lift.Id, hob.Id),
                (lift.Id, StationAction.Carry, belt.Id, cupboard.Id),
                (cupboard.Id, StationAction.Store, null, null),
            ],
            plan.OfType<UseStation>().TakeLast(5).Select(s => (s.StationId, s.Command.Action, s.Command.FromStationId, s.Command.TargetStationId)));
        Assert.Empty(KitchenPlanner.FindProblems(plan, _stations, _products, _ => new StationState()));

        lift.Change(lift.Name, lift.Placement, true, null, null, new MotorDrive(0.1, 0.2));
        Assert.Contains("'Aufzug' ist zu schwach", Assert.Single(KitchenPlanner.FindProblems(plan, _stations, _products, _ => new StationState())));
    }

    // Gibt es einen Topfschrank, kommt der Topf von dort, bei einem unter der Arbeitsplatte mit dem Aufzug.
    [Fact]
    public void PotStorage_SendsThePotThroughTheLift()
    {
        _recipe.ChangeMachineRecipe([Heat(80, 60)]);
        var belt = Add("Band", StationKind.Transporter, placement: new Placement(0, 0.9, 0, 0, 2, 0.05, 0.2));
        Add("Herd", StationKind.Hob);
        var lift = Add("Aufzug", StationKind.Lift, placement: new Placement(-1.17, 0, 0, 0, 0.32, 2.3, 0.4));
        var pots = Add("Topfschrank", StationKind.PotStorage, placement: new Placement(-0.6, 0, 0, 0, 0.8, 0.86, 0.6));
        pots.AddVessel(VesselKind.Pot, number: 1);

        var plan = Plan();

        Assert.Equal(
            [
                (pots.Id, StationAction.TakePot, null, null),
                (lift.Id, StationAction.Carry, pots.Id, belt.Id),
            ],
            plan.OfType<UseStation>().Take(2).Select(s => (s.StationId, s.Command.Action, s.Command.FromStationId, s.Command.TargetStationId)));
        Assert.Empty(KitchenPlanner.FindProblems(plan, _stations, _products, _ => new StationState()));

        lift.Change(lift.Name, lift.Placement, true, null, null, new MotorDrive(0.3, 0.2));   // für eine Dose genug, für einen Topf nicht
        Assert.Contains("'Aufzug' ist zu schwach", Assert.Single(KitchenPlanner.FindProblems(plan, _stations, _products, _ => new StationState())));
    }

    // Zwei Rezepte hintereinander: Es wird genau einmal gefragt, mit und ohne Topfschrank.
    [Theory]
    [InlineData(false, "'Nudeln' ist fertig. Essen entnehmen.")]
    [InlineData(true, "Topf 1 bei 'Herd' leeren und leer wieder hinstellen")]
    public void BetweenTwoRecipes_SomeoneEmptiesThePot(bool hasPotStorage, string expected)
    {
        var second = new Recipe("Reis", "test", servings: 2);
        foreach (var recipe in new[] { _recipe, second })
            recipe.ChangeMachineRecipe([Heat(80, 60)]);
        Add("Band", StationKind.Transporter);
        Add("Herd", StationKind.Hob);
        if (hasPotStorage)
            Add("Topfschrank", StationKind.PotStorage).AddVessel(VesselKind.Pot, number: 1);

        Assert.Equal(expected, Assert.Single(Plan(servings: 2, _recipe, second).OfType<AskPerson>()).Text);
    }

    [Theory]
    [InlineData(true, DosingKind.NotDosable)]   // eine ganze Zwiebel gehört nicht in den Topf
    [InlineData(false, DosingKind.Granular)]    // ohne Band bringt niemand die Dose
    public void WhatTheBeltCannotBring_IsAddedByHand(bool hasBelt, DosingKind dosing)
    {
        var onion = AddIngredient("Zwiebel", 1, MeasuringUnit.Piece, dosing: dosing);
        _recipe.ChangeMachineRecipe([Dose(onion, 1)]);
        Add("Herd", StationKind.Hob);
        Add("Kühlschrank", StationKind.Fridge).Store(onion.ProductId, 5);
        if (hasBelt)
            Add("Band", StationKind.Transporter);

        Assert.Contains("Zwiebel", Assert.Single(Plan().OfType<AskPerson>()).Text);
    }

    // Beides fällt vor dem Kochen auf, nicht mittendrin.
    [Fact]
    public void Problems_NameEmptyStorage_AndStationsTheBeltDoesNotReach()
    {
        var cheese = AddIngredient("Käse", 200, MeasuringUnit.Gram);
        _recipe.ChangeMachineRecipe([Dose(cheese, 100), Dose(cheese, 100)]);
        Add("Band", StationKind.Transporter);
        Add("Herd", StationKind.Hob);
        Add("Kühlschrank", StationKind.Fridge, placement: new Placement(3, 0, 0, 0, 1, 1, 1)).Store(cheese.ProductId, 150);

        var problems = KitchenPlanner.FindProblems(Plan(), _stations, _products, _ => new StationState());

        Assert.Equal(2, problems.Count);
        Assert.Contains("In 'Kühlschrank' fehlt Käse: 150 von 200 da.", problems);
        Assert.Contains(problems, p => p.Contains("'Band' kommt nicht bis 'Kühlschrank'"));
    }

    // 1 kg Topf + 5 kg Nudeln. Ein kleiner Schrittmotor schafft das nicht, einer mit Untersetzung schon.
    [Theory]
    [InlineData(0.4, true)]
    [InlineData(1, false)]
    public void Problems_NameAMotorThatIsTooWeakForThePot(double torque, bool expected)
    {
        var pasta = AddIngredient("Nudeln", 5, MeasuringUnit.Kilogram);
        _recipe.ChangeMachineRecipe([Dose(pasta, 5), Heat(100, 60)]);
        AddDoser(pasta);
        Add("Herd", StationKind.Hob);
        var belt = Add("Band", StationKind.Transporter);
        belt.Change(belt.Name, belt.Placement, true, null, null, new MotorDrive(torque, 0.2));

        var problems = KitchenPlanner.FindProblems(Plan(), _stations, _products, _ => new StationState(Level: 5000));

        Assert.Equal(expected, problems.Any(p => p.Contains("zu schwach") && p.Contains("6")));
    }

    // ---- Hilfen ----

    private static MachineStepInput Dose(Ingredient ingredient, decimal amount) =>
        new(MachineStepKind.Dose, ProductId: ingredient.ProductId, Amount: amount, Unit: ingredient.Unit);

    private static MachineStepInput Heat(int temperature, int seconds, int? power = null) =>
        new(MachineStepKind.Heat, TargetTemperature: temperature, Seconds: seconds, Power: power);

    private IReadOnlyList<PlannedStep> Plan(int servings = 2) => Plan(servings, _recipe);

    private IReadOnlyList<PlannedStep> Plan(int servings, params Recipe[] recipes)
    {
        var job = new Job("Abendessen", DateTime.UtcNow);
        // Die Navigation Recipe füllt sonst EF beim Laden.
        foreach (var recipe in recipes)
            typeof(JobItem).GetProperty(nameof(JobItem.Recipe), BindingFlags.Public | BindingFlags.Instance)!
                .SetValue(job.AddRecipe(recipe.Id, servings), recipe);
        return KitchenPlanner.Plan(job, _stations, _products, DateTime.UtcNow);
    }

    private Ingredient AddIngredient(string name, decimal amount, MeasuringUnit unit, MeasuringUnit? defaultUnit = null,
        DosingKind dosing = DosingKind.Granular)
    {
        var id = Guid.NewGuid();
        _products[id] = TestProducts.Food(name, defaultUnit ?? unit, dosing) with { Id = id };
        return _recipe.AddIngredient(id, amount, unit);
    }

    private Station AddDoser(Ingredient ingredient) => Add("Dosierer", StationKind.Doser, ingredient.ProductId);

    private Station Add(string name, StationKind kind, Guid? productId = null, Placement? placement = null)
    {
        var station = new Station(name, kind, placement ?? new Placement(0, 0, 0, 0, 1, 1, 1), productId: productId,
            capacity: kind == StationKind.Doser ? 5000 : null);
        if (kind.IsStorage())
            station.AddVessel(VesselKind.Box, number: _stations.Count);
        _stations.Add(station);
        return station;
    }
}
