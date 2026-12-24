using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Schrank, Kühlschrank, Gefrierschrank oder Kombi:
//
//   Fach zur Luke fahren → Menge in eine Dose füllen → Dose hinausschieben, aufs Band oder zum Aufzug
//
// Wie viel noch da ist und in welchem Fach, weiß die Steuerung (Station.Contents). Hier zählt, wie kalt es ist und wie
// lange es dauert.
internal sealed class VirtualStorage(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private const double GramsPerSecond = 20;
    private static readonly TimeSpan PushingTime = TimeSpan.FromSeconds(2);

    private readonly Rail _rail = new();
    private readonly Rail _freezerRail = new();   // nur Kombi: zwei Fächer, zwei Schienen
    private double _filled;                       // Gramm
    private TimeSpan _pushed;

    protected override bool NeedsPot => false;

    private bool IsCombination => Layout.Kind == StationKind.FridgeFreezer;
    private double? Fridge => Layout.Kind == StationKind.Fridge || IsCombination ? 5 : null;
    private double? Freezer => Layout.Kind == StationKind.Freezer || IsCombination ? -18 : null;

    public override StationState GetState() => base.GetState() with
    {
        Temperature = Fridge,
        FreezerTemperature = Freezer,
        Rail = Math.Round(_rail.Position, 2),
        FreezerRail = IsCombination ? Math.Round(_freezerRail.Position, 2) : null
    };

    protected override bool CanDo(StationCommand command) =>
        command is { Action: StationAction.Fetch, ProductId: not null, Amount: > 0, Unit: not null, Slot: > 0 };

    protected override string? Missing(StationCommand command) =>
        Kitchen.FindAccess(Layout) is { IsConnected: false } ? Mark("Von hier führt kein Weg zum Band.") : null;

    protected override void Start(StationCommand command) => (_filled, _pushed) = (0, TimeSpan.Zero);

    protected override void Work(StationCommand command, TimeSpan time)
    {
        var isFrozen = command.IsFrozen == true;
        var places = Carousel.PlacesIn(Layout.Kind, Layout.Placement.Width, Layout.Placement.Height, isFrozen)!.Value;
        if (!RailFor(isFrozen).MoveTo(command.Slot!.Value, Math.Max(places, command.Slot.Value), time))
            return;

        var grams = (double)command.Amount!.Value * Weight.GramsPer(command.Unit);
        if (_filled < grams)
        {
            _filled = Math.Min(grams, _filled + GramsPerSecond * time.TotalSeconds);
            return;
        }

        _pushed += time;
        if (_pushed < PushingTime)
            return;
        Kitchen.Box = new Box(grams, (isFrozen ? Freezer : Fridge) ?? Pot.RoomTemperature);
        Kitchen.HandOver(Kitchen.Box, Layout);
        Finish();
    }

    protected override void Idle(TimeSpan time)
    {
        _rail.Stop();
        _freezerRail.Stop();
    }

    protected override double Read(Signal signal) => signal switch
    {
        Signal.MotorStep => _rail.IsMoving ? StepsPerSecond : 0,
        Signal.FreezerMotorStep => _freezerRail.IsMoving ? StepsPerSecond : 0,
        Signal.MotorDirection => (_rail.IsMoving ? _rail : _freezerRail).IsForward ? 1 : 0,
        Signal.MotorEnable => _rail.IsMoving || _freezerRail.IsMoving ? 1 : 0,
        Signal.HomeSwitch => (int)Math.Round(_rail.Position) == 1 ? 1 : 0,
        Signal.Gripper or Signal.ScaleClock => IsWorking && _filled > 0 && _pushed == TimeSpan.Zero ? 1 : 0,
        Signal.ScaleData => IsWorking ? _filled : 0,
        Signal.Pusher => IsWorking && _pushed > TimeSpan.Zero ? 1 : 0,
        Signal.TemperatureSensor => Fridge ?? 0,
        Signal.FreezerSensor => Freezer ?? 0,
        _ => 0
    };

    private static double StepsPerSecond => StepperMotor.StepsPerSecond(Carousel.Speed);

    private Rail RailFor(bool isFrozen) => IsCombination && isFrozen ? _freezerRail : _rail;
}
