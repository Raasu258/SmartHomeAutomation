using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Der Auslauf am Herd: ein schwenkbares Rohr für alles Flüssige. Wasser kommt aus der Leitung wie beim Wasseranschluss,
// Öl und Essig aus Flaschen. Jede Flasche hat ihre eigene Schlauchpumpe, die durch ihre Umdrehungen genau misst.
//
// Ein Befehl mit Slot meint die Flasche auf diesem Platz, einer ohne das Wasser. Wie voll die Flaschen sind, weiß die
// Steuerung (Station.Contents).
internal sealed class VirtualSpout(LayoutStation layout, SimulatedKitchen kitchen) : VirtualWater(layout, kitchen)
{
    private const double PumpGramsPerSecond = 10;

    private readonly Arm _arm = new();
    private bool _isOverPot;

    private bool IsPumping(int slot) => _isOverPot && Current?.Slot == slot;

    protected override Guid PotPlace(StationCommand command) => command.TargetStationId!.Value;
    protected override bool IsValveOpen => _isOverPot && Current is { Slot: null };

    public override StationState GetState() => base.GetState() with { Arm = Math.Round(_arm.Angle) };

    protected override bool CanDo(StationCommand command) =>
        base.CanDo(command) && command.TargetStationId is { } hob && Kitchen.FindInLayout(hob) is not null
        && command is { Slot: null } or { Slot: > 0 and <= Carousel.Bottles, Unit: not null };

    protected override void Work(StationCommand command, TimeSpan time)
    {
        if (Kitchen.FindInLayout(command.TargetStationId!.Value) is not { } hob)
        {
            Fail(Mark("Die Zielstation gibt es nicht mehr."));
            return;
        }

        _isOverPot = _arm.MoveTo(SwingArm.AngleTo(hob.Placement, Layout.Placement), time);
        if (!_isOverPot)
            return;
        if (command.Slot is null)
        {
            base.Work(command, time);
            return;
        }
        if (Pour(command, PumpGramsPerSecond, command.Unit, time))
            Finish();
    }

    protected override bool MovePart(Signal part, bool isOut, TimeSpan time) =>
        _arm.MoveTo(isOut ? Kitchen.TestDirection(Layout.Placement).Angle : SwingArm.Parked, time);

    protected override void Idle(TimeSpan time)
    {
        _isOverPot = false;
        _arm.MoveTo(SwingArm.Parked, time);
        base.Idle(time);
    }

    protected override double Read(Signal signal) => signal switch
    {
        Signal.Pump => IsPumping(slot: 1) ? 100 : 0,
        Signal.SecondPump => IsPumping(slot: 2) ? 100 : 0,
        Signal.Arm => _arm.Angle,
        _ => base.Read(signal)
    };
}
