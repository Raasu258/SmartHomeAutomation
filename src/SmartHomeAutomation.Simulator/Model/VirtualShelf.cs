using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Was alle Schränke gemeinsam haben: feste Fächer und davor ein Shuttle, das eins nach dem anderen erledigt.
//
// Eine Unterklasse beschreibt einen Befehl als Liste von Handgriffen (Then…), die hier der Reihe nach ablaufen:
//   hinfahren → Gabel hinein → greifen → Gabel zurück → zur Luke → …
internal abstract class VirtualShelf(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private const double RollerSpeed = 0.15;   // m/s, die Rollen hinter der Öffnung
    private const double HatchSpeed = 2;       // ganz auf in einer halben Sekunde

    private readonly MoveList _moves = new();   // was noch zu tun ist
    private Cargo? _load;        // Topf oder Dose auf dem Shuttle, fährt mit ihm mit
    private Cargo? _outgoing;    // soll hinaus, ist es aber noch nicht
    private (int Slot, bool IsFrozen)? _taken;   // aus diesem Fach stammt _outgoing
    private int _rollers;        // 1 = hinaus, -1 = herein
    private double _hatch;       // Klappe: 0 = zu, 1 = offen
    private bool _isLeaving;     // hinter der Klappe steht etwas, das hinaus soll
    private bool _isAtExit;      // nach den bisher geplanten Handgriffen

    protected Shuttle Shuttle { get; } = new();
    protected override bool NeedsPot => false;

    // Ein Behälter mit einer Zutat auf der Gabel. Er gehört zum Schrank und kommt wieder in sein Fach.
    protected (int Slot, bool IsFrozen)? Container { get; set; }
    protected virtual bool IsPouring => false;

    public override StationState GetState() => base.GetState() with
    {
        Shuttle = new ShuttleState(Math.Round(Shuttle.Along, 3), Math.Round(Shuttle.Height, 3), Math.Round(Shuttle.Reach, 2),
            Container?.Slot, Container?.IsFrozen ?? false, _taken?.Slot, _taken?.IsFrozen ?? false, IsPouring),
        Rollers = _rollers,
        Hatch = Math.Round(_hatch, 2)
    };

    protected override string? Missing(StationCommand command) =>
        Kitchen.FindAccess(Layout) is { IsConnected: false } ? Mark("Von hier führt kein Weg zum Band.")
        : command.Action == StationAction.Store && Kitchen.WaitingFor(Layout) is null ? Mark("Vor der Luke steht nichts.")
        : null;

    protected override void Start(StationCommand command)
    {
        _moves.Clear();
        Container = null;
        _isAtExit = IsShuttleAtExit;
        if (command.Action == StationAction.Store)
            PlanStore(command.Slot!.Value, IsFrozen(command));
        else
        {
            _load = null;
            PlanTake(command);
        }
    }

    private bool IsShuttleAtExit => Exit is var (along, height) && Math.Abs(Shuttle.Along - along) < 0.01 && Shuttle.Height > height - 0.01;

    protected override void StartTest()
    {
        _moves.Clear();
        if (IsShuttleAtExit)
            Then(time => Shuttle.DriveTo(BesideExit, Shuttle.Height, time));
    }

    // Ruhestellung ist vor dem ersten Fach.
    protected override bool MovePart(Signal part, bool isOut, TimeSpan time)
    {
        var shelf = ShelfOf(isFrozen: false);
        var home = shelf.PositionOf(1);
        switch (part)
        {
            case Signal.Pusher:
                _rollers = isOut ? 1 : 0;
                return true;
            case Signal.Hatch:
                _hatch = StepperMotor.Approach(_hatch, isOut ? 1 : 0, HatchSpeed * time.TotalSeconds);
                return _hatch == (isOut ? 1 : 0);
            case var _ when !_moves.IsDone:   // erst von der Ablage an der Luke weg
                _moves.Advance(time);
                return false;
            case Signal.Fork:
                return (Shuttle.Reach > 0 || Shuttle.DriveTo(home.Along, home.Height, time)) && Shuttle.MoveFork(isOut, time);
            case Signal.MotorStep:
                return Shuttle.DriveTo(isOut ? shelf.PositionOf(shelf.Columns).Along : home.Along, home.Height, time);
            default:
                return Shuttle.DriveTo(home.Along, isOut ? shelf.PositionOf(shelf.Places).Height : home.Height, time);
        }
    }

    public bool IsOpen => _hatch >= 1;

    // Offen nur, solange etwas hindurch muss: Beim Kühlschrank bleibt so die Kälte drin.
    private void MoveHatch(TimeSpan time)
    {
        _isLeaving &= Kitchen.CargoAt(Layout.Id) is not null;
        var isNeeded = _isLeaving || _rollers != 0 || Kitchen.IsSomethingInFrontOf(Layout);
        _hatch = Math.Clamp(_hatch + (isNeeded ? 1 : -1) * HatchSpeed * time.TotalSeconds, 0, 1);
    }

    // Etwas aus dem Schrank holen und durch die Öffnung hinausfahren.
    protected abstract void PlanTake(StationCommand command);

    protected override void Work(StationCommand command, TimeSpan time)
    {
        MoveHatch(time);
        _moves.Advance(time);
        if (_load is not null)
            _load.Position = PositionOf(Shuttle.Along, Shuttle.Height, Shuttle.Reach);
        if (_moves.IsDone)
            Finish();
    }

    // Auch nach Not-Aus oder Störung. Was noch nicht draußen war, gilt als nie herausgeholt: Die Wiederholung fängt von vorn an.
    protected override void Idle(TimeSpan time)
    {
        Shuttle.Stop();
        MoveHatch(time);
        _rollers = 0;
        if (_outgoing is null)
            return;
        Kitchen.PutAway(_outgoing);
        (_outgoing, _load, _taken, Container) = (null, null, null, null);
    }

    // ---- Handgriffe ----

    protected void Then(Func<TimeSpan, bool> move) => _moves.Then(move);
    protected void ThenDo(Action action) => _moves.ThenDo(action);

    protected void ThenDriveTo(int slot, bool isFrozen)
    {
        if (_isAtExit)
            Then(time => Shuttle.DriveTo(BesideExit, Shuttle.Height, time));
        _isAtExit = false;
        var (along, height) = ShelfOf(isFrozen).PositionOf(slot);
        Then(time => Shuttle.DriveTo(along, height, time));
    }

    // Immer von der Seite: An der Luke ist eine Ablage, und darauf steht vielleicht schon eine Dose.
    // above: so weit darüber, zum Beispiel um etwas in diese Dose zu füllen.
    protected void ThenDriveToExit(double above = 0)
    {
        Then(time => Shuttle.DriveTo(BesideExit, Exit.Height + above, time));
        Then(time => Shuttle.DriveTo(Exit.Along, Exit.Height + above, time));
        _isAtExit = true;
    }

    private (double Along, double Height) Exit
    {
        get
        {
            var exit = Kitchen.ExitOf(Layout);
            return (Footprint.ToLocal(exit.X, exit.Z, Layout.Placement).Along, exit.Y - Layout.Placement.Y);
        }
    }

    // Ein Fach neben der Luke, zur Mitte des Schranks hin.
    private double BesideExit => Exit.Along - (Exit.Along > 0.001 ? 1 : -1) * (ShelfOf(isFrozen: false).CellWidth + 0.02);

    // Gabel ins Fach, dort action, Gabel zurück.
    protected void ThenReachIn(Action action)
    {
        Then(time => Shuttle.MoveFork(isOut: true, time));
        ThenDo(action);
        Then(time => Shuttle.MoveFork(isOut: false, time));
    }

    protected bool IsFrozen(StationCommand command) => command.IsFrozen == true || Layout.Kind == StationKind.Freezer;

    // Topf, Dose oder Behälter aus dem Fach zur Luke bringen.
    protected void ThenBringOut(Cargo cargo, int slot, bool isFrozen)
    {
        ThenDriveTo(slot, isFrozen);
        ThenReachIn(() =>
        {
            (_outgoing, _load, _taken) = (cargo, cargo, (slot, isFrozen));
            Kitchen.Put(cargo, Layout.Id, PositionOf(Shuttle.Along, Shuttle.Height, Shuttle.Reach));
        });
        ThenDriveToExit();
        ThenDo(() => SetDown(cargo));
    }

    // Ab jetzt steht es an der Luke, und das Shuttle ist wieder frei.
    protected void SetDown(Cargo cargo)
    {
        (_outgoing, _load) = (cargo, null);
        Kitchen.Put(cargo, Layout.Id, Kitchen.ExitOf(Layout));
    }

    protected void ThenPushOut(Cargo cargo)
    {
        ThenDo(() => _isLeaving = true);
        Then(_ => IsOpen);
        // Steht der Schrank am Aufzug, bleibt es hinter der Öffnung stehen: Ab da ziehen es die Rollen der Kabine.
        Then(time => Kitchen.CargoLeavesTo(Layout) is not { } goal || Roll(cargo, goal, direction: 1, time));
        ThenDo(() =>
        {
            (_outgoing, _taken) = (null, null);
            Kitchen.HandOver(cargo, Layout);
        });
    }

    private bool Roll(Cargo cargo, Point goal, int direction, TimeSpan time)
    {
        cargo.Position = cargo.Position.Towards(goal, RollerSpeed * time.TotalSeconds);
        _rollers = cargo.Position == goal ? 0 : direction;
        return _rollers == 0;
    }

    private void PlanStore(int slot, bool isFrozen)
    {
        var cargo = Kitchen.WaitingFor(Layout)!;
        if (_load != cargo)   // sonst hat das Shuttle es nach einer Störung noch auf der Gabel
        {
            ThenDriveToExit();
            Then(_ => IsOpen || cargo.HolderId == Layout.Id);   // der Aufzug hat es schon hereingerollt
            ThenDo(() => Kitchen.Put(cargo, Layout.Id, cargo.Position));
            Then(time => Roll(cargo, Kitchen.ExitOf(Layout), direction: -1, time));
            ThenDo(() => _load = cargo);
        }
        ThenDriveTo(slot, isFrozen);
        ThenReachIn(() =>
        {
            _load = null;
            Kitchen.PutAway(cargo);
        });
    }

    private ShelfGrid ShelfOf(bool isFrozen) => ShelfGrid.Of(Layout.Kind, Layout.Placement.Width, Layout.Placement.Height, isFrozen)!;

    private Point PositionOf(double along, double height, double reach)
    {
        var (x, z) = Footprint.ToRoom(along, ShelfOf(isFrozen: false).SideOf(reach, Layout.Placement.Depth), Layout.Placement);
        return new Point(x, Layout.Placement.Y + height, z);
    }

    protected override double Read(Signal signal) => signal switch
    {
        Signal.MotorStep => Shuttle.Sideways != 0 ? StepperMotor.StepsPerSecond(Shuttle.Speed) : 0,
        Signal.MotorDirection => Shuttle.Sideways > 0 ? 1 : 0,
        Signal.HeightStep => Shuttle.Upwards != 0 ? StepperMotor.StepsPerSecond(Shuttle.Speed) : 0,
        Signal.HeightDirection => Shuttle.Upwards > 0 ? 1 : 0,
        Signal.MotorEnable => IsWorking ? 1 : 0,   // auch im Stand, sonst sinkt die Gabel herunter
        Signal.HomeSwitch => Shuttle.Along <= ShelfOf(isFrozen: false).PositionOf(1).Along + 0.005 ? 1 : 0,
        Signal.HeightHomeSwitch => Shuttle.Height <= 0.025 ? 1 : 0,
        Signal.Fork => Shuttle.Reach > 0 ? 1 : 0,
        Signal.Pusher => _rollers != 0 ? 1 : 0,
        Signal.Hatch => _hatch > 0 ? 1 : 0,
        _ => 0
    };
}
