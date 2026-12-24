using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Schrank, Kühlschrank, Gefrierschrank oder Kombi: füllt die gewünschte Menge in eine Dose und stellt sie aufs Band.
// Wie viel noch da ist, weiß die Steuerung (Station.Contents), hier zählt nur, wie kalt es ist und wie lange es dauert.
internal sealed class VirtualStorage(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private const double GramsPerSecond = 20;
    private const double SecondsToFind = 5;   // Greifer fährt zum richtigen Fach

    private TimeSpan _worked;

    protected override bool NeedsPot => false;

    private double? Fridge => Layout.Kind is StationKind.Fridge or StationKind.FridgeFreezer ? 5 : null;
    private double? Freezer => Layout.Kind is StationKind.Freezer or StationKind.FridgeFreezer ? -18 : null;

    public override StationState GetState() => base.GetState() with { Temperature = Fridge, FreezerTemperature = Freezer };

    protected override bool CanDo(StationCommand command) =>
        command is { Action: StationAction.Fetch, ProductId: not null, Amount: > 0, Unit: not null };

    protected override void Start(StationCommand command) => _worked = TimeSpan.Zero;

    protected override void Work(StationCommand command, TimeSpan time)
    {
        var grams = GramsOf(command);
        _worked += time;
        if (_worked.TotalSeconds < SecondsToFind + grams / GramsPerSecond)
            return;

        var temperature = command.IsFrozen == true ? Freezer : Fridge;
        var position = Kitchen.Belt?.ClosestTo(Layout.X, Layout.Z) ?? (Layout.X, Layout.Z);
        Kitchen.Box = new Box(Layout.Id, grams, temperature ?? Pot.RoomTemperature, position);
        Finish();
    }

    protected override double Read(Signal signal) => signal switch
    {
        Signal.Gripper or Signal.ScaleClock => IsWorking ? 1 : 0,
        Signal.ScaleData => Current is { } command
            ? Math.Clamp((_worked.TotalSeconds - SecondsToFind) * GramsPerSecond, 0, GramsOf(command))
            : 0,
        Signal.TemperatureSensor => Fridge ?? 0,
        Signal.FreezerSensor => Freezer ?? 0,
        _ => 0
    };

    private static double GramsOf(StationCommand command) => (double)command.Amount!.Value * Weight.GramsPer(command.Unit);
}
