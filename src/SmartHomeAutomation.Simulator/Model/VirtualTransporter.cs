using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Das Band. Trägt immer nur eins: den Topf zu einer Station oder eine Dose zum Topf.
//
//   Topf:  Station → aufs Band ziehen → fahren → auf die nächste Station schieben
//   Dose:  steht schon auf dem Band → zum Topf fahren → auskippen → leer zurück zum Schrank
//
// Wo etwas steht, bleibt bei Not-Aus und Störung gemerkt. Eine Wiederholung macht deshalb dort weiter, wo es stehen blieb.
internal sealed class VirtualTransporter(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private const double StepsPerTurn = 200;                                      // üblicher Schrittmotor, 1,8° pro Schritt
    private const double PusherSpeed = 0.2;                                       // m/s, eigener kleiner Antrieb
    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(50);        // so fein rechnet der Motor
    private static readonly TimeSpan TippingTime = TimeSpan.FromSeconds(4);

    private readonly BeltMotor _motor = new();
    private (double X, double Z)? _pot;
    private TimeSpan _tipped;
    private bool _isPushing;
    private bool _isForward;

    protected override bool NeedsPot => false;

    private BeltDrive Drive => Layout.Drive ?? BeltDrive.Default;
    private double PotKg => (Weight.Pot + Kitchen.Pot.Grams) / 1000;
    private BeltTrack Track => new(Layout.X, Layout.Z, Layout.Width, Layout.Rotation);

    public override StationState GetState() => base.GetState() with
    {
        PotX = _pot is { } pot ? Math.Round(pot.X, 3) : null,
        PotZ = _pot is { } p ? Math.Round(p.Z, 3) : null,
        Box = Kitchen.Box is { } box
            ? new BoxState(Math.Round(box.Position.X, 3), Math.Round(box.Position.Z, 3), box.Grams > 0, box.IsTipping)
            : null,
        Motor = new MotorState(Math.Round(_motor.Speed, 3), Math.Round(_motor.LoadKg, 2), Math.Round(_motor.Effort))
    };

    protected override double Read(Signal signal) => signal switch
    {
        Signal.MotorStep => _motor.Speed / (2 * Math.PI * BeltDrive.RollerRadius) * StepsPerTurn,
        Signal.MotorDirection => _isForward ? 1 : 0,
        Signal.MotorEnable => _motor.Speed > 0 ? 1 : 0,
        Signal.Pusher => _isPushing ? 1 : 0,
        Signal.Tipper => Kitchen.Box is { IsTipping: true } ? 1 : 0,
        Signal.EndStop => Kitchen.PotAt is not null ? 1 : 0,
        _ => 0
    };

    protected override void Idle(TimeSpan time)
    {
        _motor.Stop();
        _isPushing = false;
    }

    protected override bool CanDo(StationCommand command) => command switch
    {
        { Action: StationAction.TakePot } => true,
        { Action: StationAction.MovePot, TargetStationId: { } target } => _pot is not null && Kitchen.FindInLayout(target) is not null,
        { Action: StationAction.EmptyBox, TargetStationId: { } target, FromStationId: not null } => Kitchen.FindInLayout(target) is not null,
        _ => false
    };

    protected override string? Missing(StationCommand command) => command.Action switch
    {
        StationAction.EmptyBox when Kitchen.Box is null || Kitchen.Box.StorageId != command.FromStationId => Mark("Es steht keine Dose bereit."),
        StationAction.EmptyBox when Kitchen.Box.Grams > 0 && Kitchen.PotAt != command.TargetStationId => Mark("Hier steht kein Topf."),
        _ => null
    };

    protected override void Start(StationCommand command)
    {
        _tipped = TimeSpan.Zero;
        _motor.Stop();
        if (command.Action == StationAction.TakePot)
        {
            // Der neue Topf steht am Anfang des Bands bereit.
            Kitchen.TakeNewPot();
            Kitchen.Box = null;
            _pot = Track.Start;
        }
        if (command.Action is StationAction.TakePot or StationAction.MovePot)
            Kitchen.PotAt = null;
    }

    protected override void Work(StationCommand command, TimeSpan time)
    {
        if (command.Action == StationAction.TakePot)
            Finish();
        else if (Kitchen.FindInLayout(command.TargetStationId!.Value) is not { } target)
            Fail(Mark("Die Zielstation gibt es nicht mehr."));
        else if (command.Action == StationAction.MovePot)
            MovePot(target, time);
        else
            EmptyBox(Kitchen.Box!, target, time);
    }

    private void MovePot(LayoutStation target, TimeSpan time)
    {
        _pot = Move(_pot!.Value, (target.X, target.Z), PotKg, time);
        if (_pot != (target.X, target.Z))
            return;
        Kitchen.PotAt = target.Id;
        Finish();
    }

    private void EmptyBox(Box box, LayoutStation target, TimeSpan time)
    {
        var isFull = box.Grams > 0;
        var goal = isFull ? target : Kitchen.FindInLayout(box.StorageId) ?? target;   // Schrank weg: Dose bleibt beim Topf
        var stop = Track.ClosestTo(goal.X, goal.Z);
        box.Position = Move(box.Position, stop, (Weight.Box + box.Grams) / 1000, time);
        if (box.Position != stop)
            return;

        if (!isFull)
        {
            Kitchen.Box = null;
            Finish();
            return;
        }

        box.IsTipping = true;
        _tipped += time;
        if (_tipped < TippingTime)
            return;
        Kitchen.Pot.Add(box.Grams, box.Temperature);
        (box.Grams, box.IsTipping) = (0, false);
    }

    // Ein Stück weiter Richtung Ziel: erst aufs Band schieben, dann das Band entlang, dann hinunter zum Ziel.
    private (double X, double Z) Move((double X, double Z) from, (double X, double Z) to, double loadKg, TimeSpan time)
    {
        var exit = Track.ClosestTo(to.X, to.Z);
        _isPushing = false;
        for (; time > TimeSpan.Zero && from != to; time -= Tick)
        {
            var seconds = Math.Min(Tick.TotalSeconds, time.TotalSeconds);
            var entry = Track.ClosestTo(from.X, from.Z);
            if (Distance(from, entry) >= 0.001 || Distance(entry, exit) < 0.001)
            {
                _isPushing = true;
                var next = Distance(entry, exit) < 0.001 ? to : entry;
                from = Towards(from, next, PusherSpeed * seconds);
                continue;
            }

            _isPushing = false;
            _isForward = Distance(Track.Start, exit) > Distance(Track.Start, from);
            if (BeltMotor.IsOverloaded(Drive, loadKg, Layout.Width))
            {
                _motor.Stop();
                BreakDown(Mark("Der Motor schafft das Gewicht nicht, das Band steht."));
                return from;
            }
            from = Towards(from, exit, _motor.Move(Drive, loadKg, Layout.Width, Distance(from, exit), seconds));
        }
        return from;
    }

    private static (double X, double Z) Towards((double X, double Z) from, (double X, double Z) to, double reach)
    {
        var distance = Distance(from, to);
        return distance <= reach + 1e-9 ? to : (from.X + (to.X - from.X) / distance * reach, from.Z + (to.Z - from.Z) / distance * reach);
    }

    private static double Distance((double X, double Z) a, (double X, double Z) b) =>
        Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
}
