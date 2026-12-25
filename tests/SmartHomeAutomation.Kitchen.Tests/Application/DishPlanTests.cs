using SmartHomeAutomation.Kitchen.Application.Cooking;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Tests.Application;

// Der Kreislauf der Töpfe und Dosen, ohne Rezepte drumherum. Alles steht direkt am Band.
public class DishPlanTests
{
    private static readonly Guid Rice = Guid.NewGuid();
    private static readonly Guid Milk = Guid.NewGuid();
    private static readonly Guid Chicken = Guid.NewGuid();

    private readonly List<PlannedStep> _steps = [];
    private Guid? _potId;
    private readonly Station _belt = New("Band", StationKind.Transporter);
    private readonly Station _cupboard = New("Schrank", StationKind.Cupboard);
    private readonly Station _pots = New("Topfschrank", StationKind.PotStorage);
    private readonly Station _hob = New("Herd", StationKind.Hob);
    private readonly Station _dishwasher = New("Spülmaschine", StationKind.Dishwasher);

    [Fact]
    public void UsedBox_GoesIntoTheRack_AndTheNextOneIsClean()
    {
        AddBoxes(2);
        var dishes = Start();

        Assert.Equal((1, _dishwasher, 6), Bring(dishes, Milk, SoilLevel.Residue));
        Assert.Equal((2, _dishwasher, 5), Bring(dishes, Milk, SoilLevel.Residue));

        Assert.DoesNotContain(_steps.OfType<UseStation>(), s => s.Command.Action == StationAction.Wash);
        Assert.Equal((_dishwasher.Id, 6, SoilLevel.Residue), Latest(1));
        Assert.Equal((_dishwasher.Id, 5, SoilLevel.Residue), Latest(2));
    }

    // Beide sind gebraucht: spülen, zurück in den Schrank, weiter geht's.
    [Fact]
    public void WithoutACleanBox_ItWashesFirst()
    {
        AddBoxes(2);
        var dishes = Start();
        Bring(dishes, Milk, SoilLevel.Residue);
        Bring(dishes, Milk, SoilLevel.Residue);
        _steps.Clear();

        Bring(dishes, Rice, SoilLevel.Plant);

        Assert.Equal(
            [
                StationAction.Wash,
                StationAction.TakeBox, StationAction.MoveBox, StationAction.Store,
                StationAction.TakeBox, StationAction.MoveBox, StationAction.Store,
                StationAction.Fetch, StationAction.Store,
            ],
            _steps.Cast<UseStation>().Select(s => s.Command.Action));
        Assert.Equal("Spülen: Dose 1, Dose 2", _steps[0].Text);
        Assert.Equal((_cupboard.Id, 2, SoilLevel.Clean), Latest(2));
    }

    [Fact]
    public void WithoutADishwasher_TheSameIngredientKeepsItsBox_AndAnotherOneNeedsAPerson()
    {
        AddBoxes(1);
        var dishes = Start(withDishwasher: false);

        Assert.Equal((1, _cupboard, 1), Bring(dishes, Rice, SoilLevel.Plant));
        Assert.Equal((1, _cupboard, 1), Bring(dishes, Rice, SoilLevel.Plant));
        Assert.Empty(_steps.OfType<AskPerson>());

        Bring(dishes, Milk, SoilLevel.Residue);

        Assert.Equal("Dose 1 spülen und zurück in 'Schrank' stellen, Platz 1", Assert.Single(_steps.OfType<AskPerson>()).Text);
    }

    [Fact]
    public void RawFood_NeverGoesBackIntoTheCupboardUnwashed()
    {
        AddBoxes(1);
        var dishes = Start(withDishwasher: false);

        Bring(dishes, Chicken, SoilLevel.Raw);

        Assert.Equal("Dose 1 leeren, spülen und in 'Schrank' stellen, Platz 1", Assert.IsType<AskPerson>(_steps[^1]).Text);
        Assert.Equal((_cupboard.Id, 1, SoilLevel.Clean), Latest(1));
    }

    // Reis nach Reis: derselbe Topf. Danach Milch: ein frischer, und der alte kommt in den Korb.
    [Fact]
    public void Pot_StaysForTheSameDish_AndIsReplacedForAnotherOne()
    {
        for (var number = 1; number <= 2; number++)
            _pots.AddVessel(VesselKind.Pot, number);
        var dishes = Start();
        Assert.Null(TakePot(dishes, [Rice]));
        Cook(dishes, Rice, SoilLevel.Plant);

        Assert.Equal(_hob.Id, TakePot(dishes, [Rice, Milk]));
        Assert.Equal("Topf 1 bei 'Herd' leeren und leer wieder hinstellen", Assert.IsType<AskPerson>(_steps[^1]).Text);
        Cook(dishes, Milk, SoilLevel.Residue);
        _steps.Clear();

        Assert.Null(TakePot(dishes, [Rice]));

        Assert.Equal([StationAction.MovePot, StationAction.Store, StationAction.TakePot], _steps.OfType<UseStation>().Select(s => s.Command.Action));
        Assert.Equal((true, _hob.Id), (Command(StationAction.MovePot).IsEmpty, Command(StationAction.MovePot).FromStationId));
        Assert.Equal((_dishwasher.Id, 1, SoilLevel.Residue), Latest(1, VesselKind.Pot));
        Assert.Equal(2, Command(StationAction.TakePot).Slot);
    }

    // In Topf 1 wird noch gekocht. Den darf niemand leeren, nur weil ein zweites Rezept anfängt.
    [Fact]
    public void PotInUse_IsLeftAlone()
    {
        for (var number = 1; number <= 2; number++)
            _pots.AddVessel(VesselKind.Pot, number);
        var dishes = Start();
        TakePot(dishes, [Rice]);
        dishes.Add(new AskPerson(dishes.Section, () => "Herd") { After = dishes.PotMovedTo(_potId, _hob) });
        Assert.False(dishes.IsFree(_hob));
        _steps.Clear();

        var (second, _) = dishes.TakePot([Rice]);

        Assert.NotEqual(_potId, second);
        Assert.Equal("Topf 2 aus 'Topfschrank' holen", Assert.Single(_steps).Text);
    }

    // Zwei Töpfe passen in den Korb. Gespült wird also höchstens nach jedem zweiten Gericht.
    [Fact]
    public void ManyDishesInARow_DoNotWashEveryPotAlone()
    {
        for (var number = 1; number <= 6; number++)
            _pots.AddVessel(VesselKind.Pot, number);
        var dishes = Start();

        for (var dish = 1; dish <= 5; dish++)
        {
            Assert.Null(TakePot(dishes, [Milk]));
            Cook(dishes, Milk, SoilLevel.Residue);
        }

        Assert.Equal(["Spülen: Topf 1, Topf 2", "Spülen: Topf 1, Topf 2"], _steps.Where(s => s.Text.StartsWith("Spülen")).Select(s => s.Text));
    }

    [Fact]
    public void CleaningUp_BringsEverythingBackToAFreePlace_AndThenThereIsNothingToDo()
    {
        AddBoxes(2);
        _pots.AddVessel(VesselKind.Pot, 1);
        var dishes = Start();
        TakePot(dishes, [Milk]);
        Bring(dishes, Milk, SoilLevel.Residue);
        Cook(dishes, Milk, SoilLevel.Residue);

        dishes.CleanUp();

        Assert.Equal((_cupboard.Id, 1, SoilLevel.Clean), Latest(1));
        Assert.Equal((_pots.Id, 1, SoilLevel.Clean), Latest(1, VesselKind.Pot));
        _steps.Clear();
        dishes.CleanUp();
        Assert.Empty(_steps);
    }

    // Not-Aus, während die Dose fuhr. Wo sie genau steht, sieht nur ein Mensch.
    [Fact]
    public void BoxLeftOnTheBelt_IsClearedByAPerson()
    {
        AddBoxes(1);
        var box = _cupboard.Vessels.Single();
        box.Apply(box.ToState() with { StationId = _belt.Id, Slot = null, Soil = SoilLevel.Residue, Contents = [Milk] });

        Start().CleanUp();

        var step = Assert.IsType<AskPerson>(Assert.Single(_steps));
        Assert.Equal("Dose 1 leeren, spülen und in 'Schrank' stellen, Platz 1", step.Text);
        Assert.Equal((_belt.Id, StationAction.Clear, _belt.Id), (step.Tell!.Value.StationId, step.Tell.Value.Command.Action, step.Tell.Value.Command.FromStationId));
    }

    // ---- Hilfen ----

    private static Station New(string name, StationKind kind) => new(name, kind, new Placement(0, 0, 0, 0, 1, 1, 1));

    private void AddBoxes(int count)
    {
        for (var number = 1; number <= count; number++)
            _cupboard.AddVessel(VesselKind.Box, number);
    }

    private DishPlan Start(bool withDishwasher = true)
    {
        List<Station> stations = [_belt, _cupboard, _pots, _hob];
        if (withDishwasher)
            stations.Add(_dishwasher);
        return new DishPlan(stations, DateTime.UtcNow, _steps.Add) { Section = new PlanSection(HobId: _hob.Id) };
    }

    // Eine ganze Fahrt, wie der KitchenPlanner sie plant. Zurück kommt: welche Dose, und wo sie danach steht.
    private (int Number, Station Home, int Slot) Bring(DishPlan dishes, Guid productId, SoilLevel soil)
    {
        var trip = dishes.PlanTrip(_cupboard, productId)!;
        dishes.Fetch(trip, () => "holen", StationCommand.New(StationAction.Fetch), productId, () => "Zutat", soil);
        dishes.PutAway(trip);
        return (trip.Box.Number, trip.Home, trip.Slot);
    }

    // Zurück kommt, wo der Topf schon steht, oder null: Er wartet auf dem Band.
    private Guid? TakePot(DishPlan dishes, Guid[] ingredients)
    {
        (_potId, var at) = dishes.TakePot(ingredients);
        return at;
    }

    // Ein ganzes Gericht. Danach darf der Topf geleert werden.
    private void Cook(DishPlan dishes, Guid productId, SoilLevel soil)
    {
        dishes.Add(new AskPerson(dishes.Section, () => "Herd") { After = dishes.PotMovedTo(_potId, _hob) });
        dishes.Add(new AskPerson(dishes.Section, () => "Zutat") { After = dishes.PotGets(_potId, productId, soil) });
        dishes.Release(_potId!.Value);
    }

    private StationCommand Command(StationAction action) => _steps.OfType<UseStation>().Single(s => s.Command.Action == action).Command;

    private (Guid StationId, int? Slot, SoilLevel Soil) Latest(int number, VesselKind kind = VesselKind.Box)
    {
        var vessel = _steps.SelectMany(s => s.After).Last(v => v.Kind == kind && v.Number == number);
        return (vessel.StationId, vessel.Slot, vessel.Soil);
    }
}
