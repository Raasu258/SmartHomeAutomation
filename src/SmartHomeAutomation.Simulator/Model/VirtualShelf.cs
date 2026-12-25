using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Was alle Schränke gemeinsam haben: feste Fächer und davor ein Shuttle, das eins nach dem anderen erledigt.
//
// Eine Unterklasse beschreibt einen Befehl als Liste von Handgriffen (Then…), die hier der Reihe nach ablaufen:
//   hinfahren → Gabel hinein → greifen → Gabel zurück → zur Luke → …
internal abstract class VirtualShelf(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    protected static readonly TimeSpan PushingTime = TimeSpan.FromSeconds(2);

    private readonly Queue<Func<TimeSpan, bool>> _moves = [];   // was noch zu tun ist. true = dieser Handgriff ist fertig
    private Cargo? _load;        // Topf oder Dose auf dem Shuttle, fährt mit ihm mit
    private Cargo? _outgoing;    // soll hinaus, ist es aber noch nicht
    private int? _taken;         // aus diesem Fach stammt _outgoing
    private TimeSpan _pushed;
    private bool _isAtExit;      // nach den bisher geplanten Handgriffen

    protected Shuttle Shuttle { get; } = new();
    protected bool IsPushing => IsWorking && _pushed > TimeSpan.Zero;
    protected override bool NeedsPot => false;

    // Ein Behälter mit einer Zutat auf der Gabel. Er gehört zum Schrank und kommt wieder in sein Fach.
    protected (int Slot, bool IsFrozen)? Container { get; set; }
    protected virtual bool IsPouring => false;

    public override StationState GetState() => base.GetState() with
    {
        Shuttle = new ShuttleState(Math.Round(Shuttle.Along, 3), Math.Round(Shuttle.Height, 3), Math.Round(Shuttle.Reach, 2),
            Container?.Slot, Container?.IsFrozen ?? false, _taken, IsPouring)
    };

    protected override string? Missing(StationCommand command) =>
        Kitchen.FindAccess(Layout) is { IsConnected: false } ? Mark("Von hier führt kein Weg zum Band.")
        : command.Action == StationAction.Store && Kitchen.WaitingFor(Layout) is null ? Mark("Vor der Luke steht nichts.")
        : null;

    protected override void Start(StationCommand command)
    {
        _moves.Clear();
        (Container, _pushed) = (null, TimeSpan.Zero);
        var (along, height) = Exit;
        _isAtExit = Math.Abs(Shuttle.Along - along) < 0.01 && Shuttle.Height > height - 0.01;
        if (command.Action == StationAction.Store)
            PlanStore(command.Slot!.Value);
        else
        {
            _load = null;
            PlanTake(command);
        }
    }

    // Etwas aus dem Schrank holen und an der Luke hinausschieben.
    protected abstract void PlanTake(StationCommand command);

    protected override void Work(StationCommand command, TimeSpan time)
    {
        if (_moves.TryPeek(out var move) && move(time))
            _moves.Dequeue();
        if (_load is not null)
            _load.Position = PositionOf(Shuttle.Along, Shuttle.Height, Shuttle.Reach);
        if (_moves.Count == 0)
            Finish();
    }

    // Auch nach Not-Aus oder Störung. Was noch nicht draußen war, gilt als nie herausgeholt: Die Wiederholung fängt von vorn an.
    protected override void Idle(TimeSpan time)
    {
        Shuttle.Stop();
        if (_outgoing is null)
            return;
        Kitchen.PutAway(_outgoing);
        (_outgoing, _load, _taken, Container) = (null, null, null, null);
    }

    // ---- Handgriffe ----

    protected void Then(Func<TimeSpan, bool> move) => _moves.Enqueue(move);

    protected void ThenDo(Action action) => Then(_ =>
    {
        action();
        return true;
    });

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

    // Topf oder Dose aus dem Fach zur Luke bringen.
    protected void ThenBringOut(Cargo cargo, int slot)
    {
        ThenDriveTo(slot, isFrozen: Layout.Kind == StationKind.Freezer);   // Dosen stehen bei der Kombi im Kühlteil
        ThenReachIn(() =>
        {
            (_outgoing, _load, _taken) = (cargo, cargo, slot);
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
        Then(time => (_pushed += time) >= PushingTime);
        ThenDo(() =>
        {
            (_outgoing, _taken) = (null, null);
            Kitchen.HandOver(cargo, Layout);
        });
    }

    private void PlanStore(int slot)
    {
        var cargo = Kitchen.WaitingFor(Layout)!;
        if (_load != cargo)   // sonst hat das Shuttle es nach einer Störung noch auf der Gabel
        {
            ThenDriveToExit();
            Then(time => (_pushed += time) >= PushingTime);
            ThenDo(() =>
            {
                Kitchen.Put(cargo, Layout.Id, Kitchen.ExitOf(Layout));
                (_load, _pushed) = (cargo, TimeSpan.Zero);
            });
        }
        ThenDriveTo(slot, isFrozen: Layout.Kind == StationKind.Freezer);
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
        Signal.Pusher => IsPushing ? 1 : 0,
        _ => 0
    };
}
