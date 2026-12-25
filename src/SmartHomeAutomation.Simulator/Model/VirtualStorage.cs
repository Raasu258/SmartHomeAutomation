using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Schrank, Kühlschrank, Gefrierschrank oder Kombi:
//
//   Fetch:  leere Dose zur Luke bringen → Behälter mit der Zutat holen → Menge in die Dose füllen → Behälter zurück in sein
//           Fach → Dose hinausschieben, aufs Band oder zum Aufzug
//   TakeContainer:  den ganzen Behälter zur Luke bringen und hinausschieben
//   Store:  leere Dose oder Behälter hereinholen und in sein Fach stellen
//
// Das Shuttle fährt immer im kühlen oder warmen Teil, nie im gefrorenen: Tiefgekühltes steht hinter isolierten Klappen, die
// es beim Herausziehen aufdrückt. So vereist es nicht, und bei der Kombi reicht eins für beide Teile.
//
// Wie viel noch da ist und in welchem Fach, weiß die Steuerung (Station.Contents). Hier zählt, wie kalt es ist und wie
// lange es dauert.
internal sealed class VirtualStorage(LayoutStation layout, SimulatedKitchen kitchen) : VirtualShelf(layout, kitchen)
{
    private const double GramsPerSecond = 20;
    private const double AboveBox = 0.12;   // so weit über der Luke wird ausgeschüttet, m

    private Box? _box;      // steht an der Luke auf der Waage
    private bool _isPouring;

    private bool IsCombination => Layout.Kind == StationKind.FridgeFreezer;
    private double? Fridge => Layout.Kind == StationKind.Fridge || IsCombination ? 5 : null;
    private double? Freezer => Layout.Kind == StationKind.Freezer || IsCombination ? -18 : null;

    protected override bool IsPouring => _isPouring;

    public override StationState GetState() => base.GetState() with { Temperature = Fridge, FreezerTemperature = Freezer };

    protected override bool CanDo(StationCommand command) =>
        command is { Action: StationAction.Fetch or StationAction.TakeContainer, ProductId: not null, Amount: > 0, Unit: not null, Slot: > 0 } or { Action: StationAction.Store, Slot: > 0 };

    protected override void PlanTake(StationCommand command)
    {
        var (slot, isFrozen) = (command.Slot!.Value, IsFrozen(command));
        var grams = (double)command.Amount!.Value * Weight.GramsPer(command.Unit);
        var temperature = (isFrozen ? Freezer : Fridge) ?? Pot.RoomTemperature;
        if (command.Action == StationAction.TakeContainer)
        {
            var container = new Box(grams, temperature, command.ProductId, FillingOf(command));
            ThenBringOut(container, slot, isFrozen);
            ThenPushOut(container);
            return;
        }

        var box = _box = new Box(grams: 0, temperature, filling: FillingOf(command));

        if (command.BoxSlot is { } boxSlot)
            ThenBringOut(box, boxSlot, isFrozen: Layout.Kind == StationKind.Freezer);   // Dosen stehen bei der Kombi im Kühlteil
        else
            ThenDo(() => SetDown(box));

        ThenDriveTo(slot, isFrozen);
        ThenReachIn(() => Container = (slot, isFrozen));
        ThenDriveToExit(AboveBox);
        Then(time =>
        {
            box.Grams = Math.Min(grams, box.Grams + GramsPerSecond * time.TotalSeconds);
            _isPouring = box.Grams < grams;
            return !_isPouring;
        });
        ThenDriveTo(slot, isFrozen);
        ThenReachIn(() => Container = null);
        ThenPushOut(box);
    }

    private static Filling FillingOf(StationCommand command) => Weight.IsLiquid(command.Unit) ? Filling.Liquid : Filling.Dry;

    protected override void Idle(TimeSpan time)
    {
        _isPouring = false;
        base.Idle(time);
    }

    protected override double Read(Signal signal) => signal switch
    {
        Signal.OutletDrive or Signal.ScaleClock => _isPouring ? 1 : 0,
        Signal.ScaleData => IsWorking ? _box?.Grams ?? 0 : 0,
        Signal.TemperatureSensor => Fridge ?? 0,
        Signal.FreezerSensor => Freezer ?? 0,
        _ => base.Read(signal)
    };
}
