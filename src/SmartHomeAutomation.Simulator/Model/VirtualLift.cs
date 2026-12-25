using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Der Aufzug zwischen Band und Schränken, die höher oder tiefer sind:
//
//   zur Ladung fahren → Rollen ziehen sie in die Kabine → zum Ziel fahren → Rollen fahren sie hinaus
//
// In echt braucht er eine Bremse, die ohne Strom schließt. Sonst fällt die Kabine, sobald der Motor ausgeht.
internal sealed class VirtualLift(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private const double RollerSpeed = 0.15;   // m/s, der Boden der Kabine besteht aus angetriebenen Rollen

    private readonly Motor _motor = new();
    private double? _height;                  // Boden der Kabine über dem Fußboden. null = noch nie gefahren
    private bool _isUp;
    private bool _isPushing;

    protected override bool NeedsPot => false;

    private MotorDrive Drive => Layout.Drive ?? MotorDrive.Default;
    private double Height => _height ?? (Kitchen.BeltPlacement is { } belt ? BeltAccess.SurfaceOf(belt) : Layout.Placement.Y);
    private Point Cabin => new(Layout.Placement.X, Height, Layout.Placement.Z);
    private Cargo? Inside => Kitchen.CargoAt(Layout.Id);

    public override StationState GetState() => base.GetState() with { Motor = _motor.State, Height = Math.Round(Height, 3), Rollers = !_isPushing ? 0 : Inside is null ? -1 : 1 };

    protected override bool CanDo(StationCommand command) =>
        command is { Action: StationAction.Carry, FromStationId: { } from, TargetStationId: { } target }
        && Kitchen.FindInLayout(from) is not null && Kitchen.FindInLayout(target) is not null && Kitchen.BeltPlacement is not null;

    protected override string? Missing(StationCommand command) =>
        FindCargo(command) is null ? Mark("Am Aufzug steht nichts bereit.") : null;

    protected override void Start(StationCommand command) => _motor.Stop();

    protected override void Work(StationCommand command, TimeSpan time)
    {
        if (Kitchen.FindInLayout(command.FromStationId!.Value) is not { } from || Kitchen.FindInLayout(command.TargetStationId!.Value) is not { } target
            || FindCargo(command) is not { } cargo || Kitchen.BeltPlacement is null)
        {
            Fail(Mark("Die Zielstation gibt es nicht mehr."));
            return;
        }

        for (; time > TimeSpan.Zero && IsWorking; time -= Motor.Tick)
        {
            var seconds = Math.Min(Motor.Tick.TotalSeconds, time.TotalSeconds);
            if (cargo.HolderId != Layout.Id)
                PickUp(cargo, from, seconds);
            else
                Deliver(cargo, target, seconds);
        }
    }

    // Ruhestellung ist auf Höhe des Bands.
    protected override bool MovePart(Signal part, bool isOut, TimeSpan time)
    {
        if (part == Signal.Pusher)
        {
            _isPushing = isOut;
            return true;
        }
        var home = Kitchen.BeltPlacement is { } belt ? BeltAccess.SurfaceOf(belt) : Layout.Placement.Y;
        var goal = isOut ? Math.Max(home, Layout.Placement.Y + Layout.Placement.Height * 0.7) : home;
        for (; time > TimeSpan.Zero; time -= Motor.Tick)
            if (DriveTo(goal, Math.Min(Motor.Tick.TotalSeconds, time.TotalSeconds)))
                return true;
        return false;
    }

    private void PickUp(Cargo cargo, LayoutStation from, double seconds)
    {
        if (DriveTo(Kitchen.HandoverPoint(from, Layout).Y, seconds) && Kitchen.IsOpen(from.Id) && Push(cargo, Cabin, seconds))
            Kitchen.Put(cargo, Layout.Id, Cabin);
    }

    private void Deliver(Cargo cargo, LayoutStation target, double seconds)
    {
        var exit = Kitchen.HandoverPoint(target, Layout);
        // Erst wenn die Kabine auf der richtigen Höhe steht, darf geschoben werden.
        if (!DriveTo(exit.Y, seconds) || !Kitchen.IsOpen(target.Id) || !Push(cargo, exit, seconds))
            return;

        Kitchen.Put(cargo, target.Id, exit);   // an der Luke eines Schranks holt der es selbst herein (Store)
        Finish();
    }

    // true = steht auf der richtigen Höhe
    private bool DriveTo(double height, double seconds)
    {
        var distance = Math.Abs(height - Height);
        if (distance < 0.001)
        {
            _motor.Stop();
            return true;
        }

        _isPushing = false;
        _isUp = height > Height;
        var kg = Inside?.Kilograms ?? 0;
        var load = MotorLoad.InLift(kg);
        if (Drive.IsOverloaded(load))
        {
            _motor.Stop();
            BreakDown(Mark("Der Motor schafft das Gewicht nicht, der Aufzug steht."));
            return false;
        }

        _height = Height + (_isUp ? 1 : -1) * _motor.Move(Drive, load, kg, distance, seconds);
        if (Inside is { } cargo)
            cargo.Position = cargo.Position with { Y = Height };
        return false;
    }

    private bool Push(Cargo cargo, Point target, double seconds)
    {
        _isPushing = true;
        cargo.Position = cargo.Position.Towards(target, RollerSpeed * seconds);
        return cargo.Position == target;
    }

    // Steht noch beim Absender oder ist unterwegs schon in der Kabine. Auf dem Band zählt nur, was genau vor dem Aufzug steht.
    private Cargo? FindCargo(StationCommand command) =>
        (Kitchen.FindInLayout(command.FromStationId!.Value) is { Kind: not StationKind.Transporter } from ? Kitchen.CargoAt(from.Id) : Kitchen.WaitingFor(Layout))
        ?? Inside;

    protected override void Idle(TimeSpan time)
    {
        _motor.Stop();
        _isPushing = false;
    }

    protected override double Read(Signal signal) => signal switch
    {
        Signal.MotorStep => StepperMotor.StepsPerSecond(_motor.Speed),
        Signal.MotorDirection => _isUp ? 1 : 0,
        Signal.MotorEnable or Signal.Brake => _motor.Speed > 0 ? 1 : 0,   // Bremse: Strom an = offen
        Signal.Pusher => _isPushing ? 1 : 0,
        Signal.HomeSwitch => Height < Layout.Placement.Y + 0.1 ? 1 : 0,
        Signal.LoadSensor => Inside is not null ? 1 : 0,
        _ => 0
    };
}
