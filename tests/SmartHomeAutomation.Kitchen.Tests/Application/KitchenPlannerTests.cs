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

    // Gefrorenes wird nicht umgefüllt: Sein Behälter fährt hin, der Greifer schüttet 150 g aus, und er fährt zurück. Milch kommt in einer Dose.
    [Fact]
    public void Gripper_UsesFrozenContainersDirectly_AndBoxesForTheRest()
    {
        var (peas, milk) = (AddIngredient("Erbsen", 150, MeasuringUnit.Gram), AddIngredient("Milch", 200, MeasuringUnit.Milliliter, dosing: DosingKind.Liquid));
        _recipe.ChangeMachineRecipe([Heat(80, 60), Dose(peas, 100), Dose(peas, 50), Dose(milk, 200)]);
        var belt = Add("Band", StationKind.Transporter);
        var hob = Add("Herd", StationKind.Hob);
        var gripper = Add("Greifer", StationKind.Gripper);
        var fridge = Add("Kühlschrank", StationKind.FridgeFreezer);
        fridge.Store(peas.ProductId, 1500, isFrozen: true);
        fridge.Store(milk.ProductId, 1000);

        var plan = Plan();

        var trip = plan.OfType<UseStation>().SkipWhile(s => s.Command.Action != StationAction.TakeContainer).ToList();
        Assert.Equal(
            [
                (fridge.Id, StationAction.TakeContainer, 1500m), (belt.Id, StationAction.MoveBox, null), (gripper.Id, StationAction.EmptyBox, 100m),
                (belt.Id, StationAction.MoveBox, null), (fridge.Id, StationAction.Store, null),
                (fridge.Id, StationAction.TakeContainer, 1400m),   // beim zweiten Mal ist weniger darin
            ],
            trip.Take(6).Select(s => (s.StationId, s.Command.Action, s.Command.Amount)));
        Assert.Equal([true, null, null, null, false], trip.Take(5).Select(s => s.Container?.IsOut));
        Assert.All(trip.Zip(trip.Skip(1)), pair => Assert.True(pair.Second.MustWaitFor(pair.First)));   // dazwischen fährt nichts anderes
        Assert.Single(plan.OfType<UseStation>(), s => s.Command.Action == StationAction.Fetch);         // nur die Milch
        Assert.Equal("100 g Erbsen in den Topf schütten", trip[2].Text);
        Assert.Empty(KitchenPlanner.FindProblems(plan, _stations, _products, _ => new StationState()));

        fridge.Store(peas.ProductId, 120);
        Assert.Equal("In 'Kühlschrank' fehlt Erbsen: 120 von 150 da.", Assert.Single(KitchenPlanner.FindProblems(plan, _stations, _products, _ => new StationState())));
    }

    // Zwei Minuten kochen, dann Reis: Der steht schon vor dem Herd, wenn die zwei Minuten um sind. Aber nicht viel früher, denn so lange
    // ist das Band belegt.
    [Fact]
    public void NextIngredient_IsFetchedWhileThePotIsStillCooking()
    {
        var rice = AddIngredient("Reis", 200, MeasuringUnit.Gram);
        _recipe.ChangeMachineRecipe([Heat(80, 60), new(MachineStepKind.Wait, Seconds: 600), Dose(rice, 200)]);
        Add("Band", StationKind.Transporter);
        var hob = Add("Herd", StationKind.Hob);
        var gripper = Add("Greifer", StationKind.Gripper);
        Add("Schrank", StationKind.Cupboard).Store(rice.ProductId, 1000);

        var plan = Plan();

        var wait = Assert.Single(plan.OfType<WaitTime>());
        var ahead = plan.OfType<UseStation>().Where(s => !s.Needs.Contains(hob.Id)).ToList();   // brauchen den Herd nicht
        Assert.Equal([StationAction.Fetch, StationAction.MoveBox], ahead.Select(s => s.Command.Action));
        Assert.Same(wait, ahead[0].Headstart!.Of);
        Assert.Null(ahead[1].Headstart);   // kommt gleich danach
        Assert.All(ahead, s => Assert.False(s.MustWaitFor(wait)));
        Assert.True(ahead[1].MustWaitFor(ahead[0]));
        Assert.Equal(ahead[0].Estimate + ahead[1].Estimate, ahead[0].Headstart!.Lead);   // ist genau rechtzeitig da
        Assert.InRange(ahead[0].Headstart!.Lead.TotalSeconds, 30, 90);

        // Hineingeschüttet wird erst, wenn beides fertig ist.
        var pour = plan.OfType<UseStation>().Single(s => s.StationId == gripper.Id);
        Assert.True(pour.MustWaitFor(wait) && pour.MustWaitFor(ahead[1]));
        Assert.Null(pour.Headstart);
    }

    // Nach einem Not-Aus steht der Behälter irgendwo. Bevor es weitergeht, stellt ihn jemand zurück.
    [Fact]
    public void ContainerLeftOutside_IsPutBackFirst()
    {
        var peas = AddIngredient("Erbsen", 150, MeasuringUnit.Gram);
        _recipe.ChangeMachineRecipe([Heat(80, 60)]);
        var belt = Add("Band", StationKind.Transporter);
        Add("Herd", StationKind.Hob);
        var freezer = Add("Gefrierschrank", StationKind.Freezer);
        freezer.Store(peas.ProductId, 1500);
        freezer.MarkContainer(peas.ProductId, isOut: true);

        var first = Assert.IsType<AskPerson>(Plan()[0]);

        Assert.Equal("Behälter mit Erbsen zurück in 'Gefrierschrank' stellen, Fach 2", first.Text);
        Assert.Equal((new ContainerMove(freezer.Id, peas.ProductId, IsOut: false), belt.Id), (first.Container, first.Cleared[^1]));
        Assert.Equal(first.Text, Assert.Single(KitchenPlanner.PlanCleaning(_stations, _products, DateTime.UtcNow)).Text);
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

    // Während die Nudeln kochen, kommt die Sauce dran. Jeder Topf hat seinen Herd, und wer dasselbe braucht, wartet.
    [Fact]
    public void TwoHobs_CookTwoRecipesAtTheSameTime()
    {
        var sauce = new Recipe("Sauce", "test", servings: 2);
        _recipe.ChangeMachineRecipe([Heat(100, 600), new(MachineStepKind.Mix, Seconds: 30), Heat(90, 60)]);
        sauce.ChangeMachineRecipe([Heat(60, 60), new(MachineStepKind.Mix, Seconds: 30), new(MachineStepKind.Wait, Seconds: 1200)]);
        AddKitchenWithTwoHobs();

        var plan = Plan(servings: 2, _recipe, sauce);

        var heats = plan.OfType<UseStation>().Where(s => s.Command.Action == StationAction.Heat).ToList();
        Assert.Equal(["Nudeln", "Sauce", "Nudeln"], heats.Select(s => s.Section.RecipeName));
        Assert.Equal(["Herd 1", "Herd 2", "Herd 1"], heats.Select(s => NameOf(s.StationId)));
        Assert.False(heats[1].MustWaitFor(heats[0]));
        Assert.True(heats[2].MustWaitFor(heats[0]));

        // Die Sauce war schneller am Rührer. Zum Warten fährt sie zurück auf ihren Herd und macht für die Nudeln Platz.
        var mixer = _stations.Single(s => s.Kind == StationKind.Mixer).Id;
        var moves = plan.OfType<UseStation>().Where(s => s.Command.Action == StationAction.MovePot).ToList();
        var toMixer = moves.FindIndex(m => m.Command.TargetStationId == mixer && m.Section.RecipeName == "Nudeln");
        Assert.Equal(("Sauce", mixer, "Herd 2"),
            (moves[toMixer - 1].Section.RecipeName, moves[toMixer - 1].Command.FromStationId, NameOf(moves[toMixer - 1].Command.TargetStationId!.Value)));
        Assert.True(moves[toMixer].MustWaitFor(moves[toMixer - 1]));
        Assert.False(moves[toMixer].MustWaitFor(plan.OfType<WaitTime>().Single()));

        // Am Ende steht jeder in seiner Ausgabe.
        Assert.Equal(["Ausgabe 1", "Ausgabe 2"],
            plan.SelectMany(s => s.After).GroupBy(v => v.Id).Select(v => NameOf(v.Last().StationId)).Order());
        Assert.Empty(plan.OfType<AskPerson>());
    }

    // Das Wichtigste an der Reihenfolge: Führt man immer nur aus, was laut MustWaitFor schon darf, egal in welcher
    // Reihenfolge, steht nie zweimal etwas am selben Platz, und jeder Topf fährt von dort los, wo er wirklich ist.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]    // dann wird vieles schon geholt, während der Topf noch heizt
    public void AnyAllowedOrder_IsSafe(bool hasGripper)
    {
        var rice = AddIngredient("Reis", 2500, MeasuringUnit.Gram);
        var milk = AddIngredient("Milch", 1500, MeasuringUnit.Milliliter);
        AddKitchenWithTwoHobs();
        if (hasGripper)
            Add("Greifer", StationKind.Gripper);
        _stations.Single(s => s.Kind == StationKind.Fridge).Store(rice.ProductId, 50000);
        _stations.Single(s => s.Kind == StationKind.Fridge).Store(milk.ProductId, 50000);
        var recipes = Enumerable.Range(1, 5).Select(i =>
        {
            var recipe = new Recipe($"Rezept {i}", "test", servings: 2);
            recipe.AddIngredient(rice.ProductId, 2500, MeasuringUnit.Gram);
            recipe.AddIngredient(milk.ProductId, 1500, MeasuringUnit.Milliliter);
            recipe.ChangeMachineRecipe([Dose(milk, 1000), Heat(80, i * 100), Dose(milk, 500), new(MachineStepKind.Mix, Seconds: i * 20), Dose(rice, 2500), Heat(90, 60), new(MachineStepKind.Mix, Seconds: 30)]);
            return recipe;
        }).ToArray();
        var plan = Plan(servings: 2, recipes);
        Assert.Equal(hasGripper, plan.Any(s => s.Headstart is not null));
        var start = _stations.SelectMany(s => s.Vessels).ToDictionary(v => v.Id, v => (v.StationId, v.Slot));

        for (var seed = 0; seed < 200; seed++)
        {
            var random = new Random(seed);
            var places = start.ToDictionary();
            var open = Enumerable.Range(0, plan.Count).ToList();
            while (open.Count > 0)
            {
                var allowed = open.Where(i => !open.TakeWhile(j => j < i).Any(j => plan[i].MustWaitFor(plan[j]))).ToList();
                var next = allowed[random.Next(allowed.Count)];
                open.Remove(next);
                if (plan[next] is UseStation { Command: { Action: StationAction.MovePot, FromStationId: { } from } } move)
                    Assert.Equal(from, places[move.After.Single().Id].StationId);
                foreach (var vessel in plan[next].After)
                    places[vessel.Id] = (vessel.StationId, vessel.Slot);
                var occupied = places.Values.Where(p => p.Slot is not null || NameOf(p.StationId) != "Band").ToList();
                Assert.Equal(occupied.Count, occupied.Distinct().Count());
                Assert.True(places.Values.Count(p => p.Slot is null && NameOf(p.StationId) == "Band") <= 1, $"Zwei Sachen auf dem Band, Schritt {next}: {plan[next].Text}");
            }
        }
    }

    // Ohne Nummern oder ohne zweiten Herd am Band bleibt es bei einem Topf.
    [Theory]
    [InlineData(1, 0.0)]
    [InlineData(2, 5.0)]
    public void OnePotOnly_WhenTheKitchenCannotHandleTwo(int pots, double secondHobX)
    {
        var second = new Recipe("Reis", "test", servings: 2);
        foreach (var recipe in new[] { _recipe, second })
            recipe.ChangeMachineRecipe([Heat(80, 60)]);
        AddKitchenWithTwoHobs(pots, secondHobX);

        var plan = Plan(servings: 2, _recipe, second);

        Assert.All(plan.Zip(plan.Skip(1)), pair => Assert.True(pair.Second.MustWaitFor(pair.First)));
        Assert.Single(plan.OfType<UseStation>().Where(s => s.Command.Action == StationAction.Heat).Select(s => s.StationId).Distinct());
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

    // 1000 ml sind drin, 350 davon in den Nudeln. Vorher kommt kaltes Wasser dazu, denn kochendes lässt sich nicht pumpen.
    [Fact]
    public void Draining_CoolsDownFirst_AndKeepsHobAndGripperFree()
    {
        var (water, pasta) = (AddIngredient("Wasser", 1000, MeasuringUnit.Milliliter), AddIngredient("Nudeln", 200, MeasuringUnit.Gram));
        _recipe.ChangeMachineRecipe([Dose(water, 1000), Dose(pasta, 200), Heat(98, 600), new(MachineStepKind.Drain)]);
        Add("Band", StationKind.Transporter);
        AddDoser(pasta);
        var hob = Add("Herd", StationKind.Hob);
        var gripper = Add("Greifer", StationKind.Gripper);
        var spout = Add("Auslauf", StationKind.Spout, water.ProductId);
        var drain = Add("Abgießer", StationKind.Drain);

        var plan = Plan();

        var steps = plan.OfType<UseStation>().SkipWhile(s => s.Command.Action != StationAction.Heat).ToList();
        Assert.Equal(
            [
                (hob.Id, StationAction.Heat, null, null),
                (spout.Id, StationAction.Dose, 400m, hob.Id),
                (drain.Id, StationAction.Drain, 1000m, hob.Id),
            ],
            steps.Select(s => (s.StationId, s.Command.Action, s.Command.Amount, s.Command.TargetStationId)));
        Assert.Contains("400 ml kaltes Wasser", steps[1].Text);
        Assert.Equal("Etwa 1000 ml Wasser abgießen", steps[2].Text);
        Assert.Superset(new HashSet<Guid> { hob.Id, gripper.Id, drain.Id }, steps[2].Needs.ToHashSet());
        Assert.Empty(plan.OfType<AskPerson>());
    }

    [Fact]
    public void WithoutADrain_SomeoneHasToPourTheWaterOff()
    {
        var water = AddIngredient("Wasser", 1000, MeasuringUnit.Milliliter);
        _recipe.ChangeMachineRecipe([Dose(water, 1000), Heat(98, 600), new(MachineStepKind.Drain, Instruction: "Nicht abschrecken")]);
        Add("Band", StationKind.Transporter);
        Add("Herd", StationKind.Hob);
        AddDoser(water);
        Add("Abgießer", StationKind.Drain, placement: new Placement(0.7, 0, 0, 0, 0.1, 0.5, 0.2));   // zu weit weg

        Assert.Equal("Wasser von Hand abgießen, am Herd fehlt ein Abgießer. Nicht abschrecken", Assert.Single(Plan().OfType<AskPerson>()).Text);
    }

    // ---- Hilfen ----

    private static MachineStepInput Dose(Ingredient ingredient, decimal amount) =>
        new(MachineStepKind.Dose, ProductId: ingredient.ProductId, Amount: amount, Unit: ingredient.Unit);

    private static MachineStepInput Heat(int temperature, int seconds, int? power = null) =>
        new(MachineStepKind.Heat, TargetTemperature: temperature, Seconds: seconds, Power: power);

    private IReadOnlyList<PlannedStep> Plan(int servings = 2) => Plan(servings, _recipe);

    private IReadOnlyList<PlannedStep> Plan(int servings, params Recipe[] recipes) =>
        KitchenPlanner.Plan(Job.ForPlanning("Abendessen", recipes.Select(r => (r, servings))), _stations, _products, DateTime.UtcNow);

    private Ingredient AddIngredient(string name, decimal amount, MeasuringUnit unit, MeasuringUnit? defaultUnit = null,
        DosingKind dosing = DosingKind.Granular)
    {
        var id = Guid.NewGuid();
        _products[id] = TestProducts.Food(name, defaultUnit ?? unit, dosing) with { Id = id };
        return _recipe.AddIngredient(id, amount, unit);
    }

    private void AddKitchenWithTwoHobs(int pots = 6, double secondHobX = 0)
    {
        Add("Band", StationKind.Transporter);
        Add("Herd 1", StationKind.Hob);
        Add("Herd 2", StationKind.Hob, placement: new Placement(secondHobX, 0, 0, 0, 1, 1, 1));
        Add("Rührer", StationKind.Mixer);
        Add("Ausgabe 1", StationKind.Serving);
        Add("Ausgabe 2", StationKind.Serving);
        Add("Spülmaschine", StationKind.Dishwasher);
        Add("Kühlschrank", StationKind.Fridge).AddVessel(VesselKind.Box, number: 20);
        var storage = Add("Topfschrank", StationKind.PotStorage, placement: new Placement(0, 0, 0, 0, 2, 2, 1));
        for (var number = 1; number <= pots; number++)
            storage.AddVessel(VesselKind.Pot, number);
    }

    private string NameOf(Guid stationId) => _stations.Single(s => s.Id == stationId).Name;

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
