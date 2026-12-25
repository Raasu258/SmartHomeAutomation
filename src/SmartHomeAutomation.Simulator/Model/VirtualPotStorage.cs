using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Der Topfschrank: saubere Töpfe an einer Schiene, wie die Fächer im Vorratsschrank.
//
//   TakePot:  Topf zur Luke fahren → hinausschieben, aufs Band oder zum Aufzug
//   Store:    freien Platz zur Luke fahren → Topf hereinholen
//
// Auf welchem Platz einer steht, weiß die Steuerung (Station.Vessels).
internal sealed class VirtualPotStorage(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private static readonly TimeSpan PushingTime = TimeSpan.FromSeconds(2);

    private readonly Rail _rail = new(Carousel.PotSpacing);
    private TimeSpan _pushed;

    protected override bool NeedsPot => false;

    private int Places => Carousel.PlacesIn(Layout.Kind, Layout.Placement.Width, Layout.Placement.Height)!.Value;

    public override StationState GetState() => base.GetState() with { Rail = Math.Round(_rail.Position, 2) };

    protected override bool CanDo(StationCommand command) => command is { Action: StationAction.TakePot or StationAction.Store, Slot: > 0 };

    protected override string? Missing(StationCommand command) =>
        Kitchen.FindAccess(Layout) is { IsConnected: false } ? Mark("Von hier führt kein Weg zum Band.")
        : command.Action == StationAction.Store && Kitchen.WaitingFor(Layout) is not Pot ? Mark("Vor der Luke steht nichts.")
        : null;

    protected override void Start(StationCommand command) => _pushed = TimeSpan.Zero;

    protected override void Work(StationCommand command, TimeSpan time)
    {
        if (!_rail.MoveTo(command.Slot!.Value, Math.Max(Places, command.Slot.Value), time))
            return;

        _pushed += time;
        if (_pushed < PushingTime)
            return;
        if (command.Action == StationAction.TakePot)
        {
            Kitchen.TakeNewPot();
            Kitchen.HandOver(Kitchen.Pot, Layout);
        }
        else if (Kitchen.WaitingFor(Layout) is { } pot)
            Kitchen.PutAway(pot);
        Finish();
    }

    protected override void Idle(TimeSpan time) => _rail.Stop();

    protected override double Read(Signal signal) => signal switch
    {
        Signal.MotorStep => _rail.IsMoving ? StepperMotor.StepsPerSecond(Carousel.Speed) : 0,
        Signal.MotorDirection => _rail.IsForward ? 1 : 0,
        Signal.MotorEnable => _rail.IsMoving ? 1 : 0,
        Signal.HomeSwitch => (int)Math.Round(_rail.Position) == 1 ? 1 : 0,
        Signal.Pusher => IsWorking && _pushed > TimeSpan.Zero ? 1 : 0,
        _ => 0
    };
}
