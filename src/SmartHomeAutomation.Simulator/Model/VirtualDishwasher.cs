using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;

namespace SmartHomeAutomation.Simulator.Model;

// Die Spülmaschine: eine kleine Gläserspülmaschine, deren Korb an einem Aufzug hängt.
//
//   Beladen (Store):  Korb steht oben neben dem Band → Wendearm hebt Topf oder Dose hoch, dreht sie um und stellt sie kopfüber hinein
//   Spülen (Wash):    Korb hinunter → Klappe zu → Programm → Korb hinauf → trocknen
//   Ausräumen (TakePot, TakeBox):  derselbe Weg zurück aufs Band
//
// So muss nichts in die Maschine hineingreifen. Was auf welchem Platz steht, weiß die Steuerung (Station.Vessels).
internal sealed class VirtualDishwasher(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private const double RackSpeed = 0.1;      // m/s
    private const double RackDown = 0.3;       // Boden des Korbs in der Maschine, m über ihrer Unterkante
    private const double ArmSpeed = 0.25;      // m/s
    private const double TurnSpeed = 90;       // Grad pro Sekunde
    private const double Lifted = 0.22;        // so hoch über Band und Korb wird gedreht, m
    private const double RackFloor = 0.01;
    private static readonly TimeSpan ButtonTime = TimeSpan.FromSeconds(1);

    private double? _height;                   // Boden des Korbs. null = noch nie gefahren, also oben
    private bool _isMoving;
    private bool _isUp;
    private readonly MoveList _moves = new();
    private Cargo? _held;                      // am Wendearm
    private Point? _arm;                       // wo er etwas hält oder zuletzt gehalten hat
    private TimeSpan _washed;
    private TimeSpan _dried;

    protected override bool NeedsPot => false;

    private double Top => Kitchen.BeltPlacement is { } belt ? BeltAccess.HatchHeight(Layout.Placement, belt) : Layout.Placement.Y + Layout.Placement.Height;
    private double Bottom => Math.Min(Layout.Placement.Y + RackDown, Top);
    private double Height => _height ?? Top;
    private TimeSpan Program => TimeSpan.FromSeconds(Current?.Seconds ?? 0);
    private bool IsProgramRunning => IsWorking && _washed > TimeSpan.Zero && _washed < Program;

    public override StationState GetState() => base.GetState() with
    {
        Height = Math.Round(Height, 3),
        Gripper = Arm is var arm && Footprint.ToLocal(arm.X, arm.Z, Layout.Placement) is var (along, side)
            ? new GripperState(Math.Round(along, 3), Math.Round(side, 3), Math.Round(arm.Y - Layout.Placement.Y, 3), _held is not null, IsPouring: false)
            : null
    };

    // Ruht über dem Korb, ganz hinten.
    private Point Arm => _arm ?? RackPoint((0, -Layout.Placement.Depth / 2 + 0.1), Top + Lifted);

    protected override bool CanDo(StationCommand command) => command
        is { Action: StationAction.Store or StationAction.TakePot or StationAction.TakeBox, Slot: > 0 }
        or { Action: StationAction.Wash, Seconds: > 0 };

    protected override string? Missing(StationCommand command) =>
        command.Action != StationAction.Wash && Kitchen.FindAccess(Layout) is { IsConnected: false } ? Mark("Von hier führt kein Weg zum Band.")
        : command.Action == StationAction.Store && Kitchen.WaitingFor(Layout) is null ? Mark("Vor der Luke steht nichts.")
        : null;

    protected override void Start(StationCommand command) =>
        (_washed, _dried) = (TimeSpan.Zero, TimeSpan.Zero);

    private void PlanArm(StationCommand command)
    {
        // Nach einer Störung hält er es vielleicht noch.
        Cargo cargo = command.Action switch
        {
            StationAction.TakePot => new Pot(),
            StationAction.TakeBox => new Box(grams: 0, Pot.RoomTemperature),
            _ => Kitchen.WaitingFor(Layout)!
        };
        var kind = cargo is Pot ? VesselKind.Pot : VesselKind.Box;
        var height = kind == VesselKind.Pot ? GripperRail.PotRim : 0.09;
        // Gemeldet wird immer, wo der Boden wäre, wenn es aufrecht stünde. Gedreht wird um den Punkt, an dem die Klaue zupackt.
        var inRack = RackPoint(DishRack.PositionOf(kind, command.Slot!.Value, Layout.Placement.Width, Layout.Placement.Depth), Top + RackFloor + height - 2 * GripperRail.GripHeight);
        var onBelt = Kitchen.CargoLeavesTo(Layout) ?? Kitchen.ExitOf(Layout);
        var isLoading = command.Action == StationAction.Store;

        if (!isLoading)
            (cargo.Position, cargo.Tilt) = (inRack, 180);
        _moves.ThenDo(() =>
        {
            _held = cargo;
            Kitchen.Put(cargo, Layout.Id, cargo.Position);
        });
        var goal = isLoading ? inRack : onBelt;
        _moves.Then(time => MoveArm(cargo, cargo.Position with { Y = Top + Lifted }, cargo.Tilt, time));
        _moves.Then(time => MoveArm(cargo, goal with { Y = Top + Lifted }, isLoading ? 180 : 0, time));
        _moves.Then(time => MoveArm(cargo, goal, isLoading ? 180 : 0, time));
        _moves.ThenDo(() =>
        {
            _held = null;
            if (isLoading)
                Kitchen.PutAway(cargo);
            else
                Kitchen.HandOver(cargo, Layout);
        });
    }

    private bool MoveArm(Cargo cargo, Point goal, double tilt, TimeSpan time)
    {
        var turn = TurnSpeed * time.TotalSeconds;
        cargo.Position = cargo.Position.Towards(goal, ArmSpeed * time.TotalSeconds);
        cargo.Tilt = Math.Abs(tilt - cargo.Tilt) <= turn ? tilt : cargo.Tilt + Math.Sign(tilt - cargo.Tilt) * turn;
        _arm = cargo.Position;
        return cargo.Position == goal && cargo.Tilt == tilt;
    }

    private Point RackPoint((double Along, double Side) place, double height)
    {
        var (x, z) = Footprint.ToRoom(place.Along, place.Side, Layout.Placement);
        return new Point(x, height, z);
    }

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

        if (_moves.IsDone)
            PlanArm(command);
        _moves.Advance(time);
        if (_moves.IsDone)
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

    protected override bool MovePart(Signal part, bool isOut, TimeSpan time) => MoveRack(isOut ? Bottom : Top, time);

    protected override void Idle(TimeSpan time)
    {
        _isMoving = false;
        _moves.Clear();   // was er hält, hält er weiter
    }

    protected override double Read(Signal signal) => signal switch
    {
        Signal.MotorStep => _isMoving ? StepperMotor.StepsPerSecond(RackSpeed) : 0,
        Signal.MotorDirection => _isUp ? 1 : 0,
        Signal.MotorEnable => _isMoving ? 1 : 0,
        Signal.HomeSwitch => Height <= Bottom ? 1 : 0,
        Signal.Pusher => _moves.IsDone ? 0 : 1,
        Signal.Claw => _held is null ? 0 : 1,
        Signal.Tilt => _held?.Tilt ?? 0,
        Signal.Door => Height > Bottom ? 1 : 0,   // offen
        Signal.Program => IsProgramRunning && _washed <= ButtonTime ? 1 : 0,
        Signal.ProgramRunning => IsProgramRunning ? 1 : 0,
        _ => 0
    };
}
