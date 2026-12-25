using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;

namespace SmartHomeAutomation.Simulator.Model;

// Die Spülmaschine: eine kleine Gläserspülmaschine, deren Korb an einem Aufzug hängt.
//
//   Beladen (Store):  Korb steht oben neben dem Band → Schieber holt Topf oder Dose herein
//   Spülen (Wash):    Korb hinunter → Klappe zu → Programm → Korb hinauf → trocknen
//   Ausräumen (TakePot, TakeBox):  zurück aufs Band schieben
//
// So muss nichts in die Maschine hineingreifen. Was auf welchem Platz steht, weiß die Steuerung (Station.Vessels).
internal sealed class VirtualDishwasher(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private const double RackSpeed = 0.1;      // m/s
    private const double RackDown = 0.3;       // Boden des Korbs in der Maschine, m über ihrer Unterkante
    private static readonly TimeSpan PushingTime = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ButtonTime = TimeSpan.FromSeconds(1);

    private double? _height;                   // Boden des Korbs. null = noch nie gefahren, also oben
    private bool _isMoving;
    private bool _isUp;
    private TimeSpan _pushed;
    private TimeSpan _washed;
    private TimeSpan _dried;

    protected override bool NeedsPot => false;

    private double Top => Kitchen.BeltPlacement is { } belt ? BeltAccess.HatchHeight(Layout.Placement, belt) : Layout.Placement.Y + Layout.Placement.Height;
    private double Bottom => Math.Min(Layout.Placement.Y + RackDown, Top);
    private double Height => _height ?? Top;
    private TimeSpan Program => TimeSpan.FromSeconds(Current?.Seconds ?? 0);
    private bool IsProgramRunning => IsWorking && _washed > TimeSpan.Zero && _washed < Program;

    public override StationState GetState() => base.GetState() with { Height = Math.Round(Height, 3) };

    protected override bool CanDo(StationCommand command) => command
        is { Action: StationAction.Store or StationAction.TakePot or StationAction.TakeBox, Slot: > 0 }
        or { Action: StationAction.Wash, Seconds: > 0 };

    protected override string? Missing(StationCommand command) =>
        command.Action != StationAction.Wash && Kitchen.FindAccess(Layout) is { IsConnected: false } ? Mark("Von hier führt kein Weg zum Band.")
        : command.Action == StationAction.Store && Kitchen.WaitingFor(Layout) is null ? Mark("Vor der Luke steht nichts.")
        : null;

    protected override void Start(StationCommand command) => (_pushed, _washed, _dried) = (TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero);

    protected override void Work(StationCommand command, TimeSpan time)
    {
        if (command.Action == StationAction.Wash && _washed < Program)
        {
            if (MoveRack(Bottom, time))
                _washed += time;
            return;
        }
        if (!MoveRack(Top, time))
            return;

        if (command.Action == StationAction.Wash)
        {
            _dried += time;   // die Restwärme genügt, der Korb steht dafür offen
            if (_dried >= TimeSpan.FromSeconds(DishRack.DrySeconds))
                Finish();
            return;
        }

        _pushed += time;
        if (_pushed < PushingTime)
            return;
        switch (command.Action)
        {
            case StationAction.TakePot:
                Kitchen.TakeNewPot();
                Kitchen.HandOver(Kitchen.Pot, Layout);
                break;
            case StationAction.TakeBox:
                Kitchen.Box = new Box(grams: 0, Pot.RoomTemperature);
                Kitchen.HandOver(Kitchen.Box, Layout);
                break;
            case StationAction.Store when Kitchen.WaitingFor(Layout) is { } cargo:
                Kitchen.PutAway(cargo);
                break;
        }
        Finish();
    }

    // true = er ist da
    private bool MoveRack(double height, TimeSpan time)
    {
        var (distance, step) = (Math.Abs(height - Height), RackSpeed * time.TotalSeconds);
        _isMoving = distance > step;
        _isUp = height > Height;
        _height = _isMoving ? Height + (_isUp ? step : -step) : height;
        return !_isMoving;
    }

    protected override void Idle(TimeSpan time) => _isMoving = false;

    protected override double Read(Signal signal) => signal switch
    {
        Signal.MotorStep => _isMoving ? StepperMotor.StepsPerSecond(RackSpeed) : 0,
        Signal.MotorDirection => _isUp ? 1 : 0,
        Signal.MotorEnable => _isMoving ? 1 : 0,
        Signal.HomeSwitch => Height <= Bottom ? 1 : 0,
        Signal.Pusher => IsWorking && _pushed > TimeSpan.Zero ? 1 : 0,
        Signal.Door => Height > Bottom ? 1 : 0,   // offen
        Signal.Program => IsProgramRunning && _washed <= ButtonTime ? 1 : 0,
        Signal.ProgramRunning => IsProgramRunning ? 1 : 0,
        _ => 0
    };
}
