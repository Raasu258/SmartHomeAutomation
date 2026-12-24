using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Der Topfschrank: saubere Töpfe an einer Schiene, wie die Fächer im Vorratsschrank.
//
//   nächsten Topf zur Luke fahren → hinausschieben, aufs Band oder zum Aufzug
//
// Die Töpfe gehen der Reihe nach weg, von Platz 1 an. "Auffüllen" heißt: Jemand hat gespült und alle zurückgehängt.
internal sealed class VirtualPotStorage(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private static readonly TimeSpan PushingTime = TimeSpan.FromSeconds(2);

    private readonly Rail _rail = new(Carousel.PotSpacing);
    private int _taken;
    private TimeSpan _pushed;

    protected override bool NeedsPot => false;

    private int Places => Carousel.PlacesIn(Layout.Kind, Layout.Placement.Width, Layout.Placement.Height)!.Value;
    private int Left => Math.Max(0, Places - _taken);   // wer den Schrank verkleinert, hat weniger

    public override StationState GetState() => base.GetState() with { Level = Left, Rail = Math.Round(_rail.Position, 2) };

    protected override bool CanDo(StationCommand command) => command.Action == StationAction.TakePot;

    protected override string? Missing(StationCommand command) =>
        Kitchen.FindAccess(Layout) is { IsConnected: false } ? Mark("Von hier führt kein Weg zum Band.")
        : Left == 0 ? Mark("Es ist kein sauberer Topf mehr da.")
        : null;

    protected override void Start(StationCommand command) => _pushed = TimeSpan.Zero;

    protected override void Work(StationCommand command, TimeSpan time)
    {
        if (!_rail.MoveTo(_taken + 1, Math.Max(Places, _taken + 1), time))
            return;

        _pushed += time;
        if (_pushed < PushingTime)
            return;
        _taken++;
        Kitchen.TakeNewPot();
        Kitchen.HandOver(Kitchen.Pot, Layout);
        Finish();
    }

    protected override void Refill() => _taken = 0;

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
