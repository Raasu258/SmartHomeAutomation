using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Das Band. Trägt immer nur eins: einen Topf zu einer Station oder eine Dose zum Topf. Andere Töpfe stehen derweil auf ihren
// Stationen und sind nicht im Weg.
//
//   Topf:  Station → aufs Band ziehen → fahren → auf die nächste Station schieben
//   Dose:  steht schon auf dem Band → zum Topf fahren → auskippen → leer zu Schrank, Aufzug oder Spülmaschine
//
// Was in einen Schrank, den Aufzug oder die Spülmaschine soll, bleibt davor auf dem Band stehen. Hereinholen müssen sie es selbst.
//
// Wo etwas steht, bleibt bei Not-Aus und Störung gemerkt. Eine Wiederholung macht deshalb dort weiter, wo es stehen blieb.
internal sealed class VirtualTransporter(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private const double PusherSpeed = 0.2;                                       // m/s, eigener kleiner Antrieb
    private static readonly TimeSpan TippingTime = TimeSpan.FromSeconds(4);

    private readonly Motor _motor = new();
    private Pot? _pot;          // wird gerade gefahren
    private TimeSpan _tipped;
    private bool _isPushing;
    private bool _isForward;

    protected override bool NeedsPot => false;

    private MotorDrive Drive => Layout.Drive ?? MotorDrive.Default;
    private BeltTrack Track => BeltTrack.Of(Layout.Placement);
    private Box? Box => Kitchen.CargoAt(Layout.Id) as Box;

    // Bei einer Wiederholung steht er schon auf dem Band, sonst noch auf seiner Station.
    private Pot? FindPot(StationCommand command) =>
        Kitchen.CargoAt(Layout.Id) as Pot ?? (command.FromStationId is { } from ? Kitchen.PotAt(from) : null);

    private double Surface => BeltAccess.SurfaceOf(Layout.Placement);

    public override StationState GetState() => base.GetState() with { Motor = _motor.State };

    protected override double Read(Signal signal) => signal switch
    {
        Signal.MotorStep => StepperMotor.StepsPerSecond(_motor.Speed),
        Signal.MotorDirection => _isForward ? 1 : 0,
        Signal.MotorEnable => _motor.Speed > 0 ? 1 : 0,
        Signal.Pusher => _isPushing ? 1 : 0,
        Signal.Tipper => Box is { IsTipping: true } ? 1 : 0,
        Signal.EndStop => Kitchen.Pots.Any(p => !p.IsLoose) ? 1 : 0,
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
        { Action: StationAction.MovePot, TargetStationId: { } target } => Kitchen.FindInLayout(target) is not null
            && (command.FromStationId is not { } from || Kitchen.FindInLayout(from) is not null),
        { Action: StationAction.MoveBox, TargetStationId: { } target } => Kitchen.FindInLayout(target) is not null,
        { Action: StationAction.EmptyBox, TargetStationId: { } target, FromStationId: not null } => Kitchen.FindInLayout(target) is not null,
        _ => false
    };

    protected override string? Missing(StationCommand command) => command.Action switch
    {
        StationAction.MovePot when command.IsEmpty != true && FindPot(command) is null => Mark("Auf dem Band steht kein Topf."),
        StationAction.EmptyBox or StationAction.MoveBox when Box is null => Mark("Es steht keine Dose bereit."),
        StationAction.EmptyBox when Box!.Grams > 0 && Kitchen.PotAt(command.TargetStationId!.Value) is null => Mark("Hier steht kein Topf."),
        _ => null
    };

    protected override void Start(StationCommand command)
    {
        _tipped = TimeSpan.Zero;
        _motor.Stop();
        if (command.Action == StationAction.TakePot)
        {
            // Der neue Topf steht am Anfang des Bands bereit. So geht es nur ohne Topfschrank, und dann gibt es immer nur einen.
            foreach (var old in Kitchen.Pots.ToList())
                Kitchen.PutAway(old);
            Kitchen.Put(new Pot(), Layout.Id, OnBelt(Track.Start));
        }
        if (command.Action == StationAction.MovePot)
        {
            _pot = FindPot(command);
            if (command.IsEmpty == true)
            {
                // Nach einem Neustart weiß der Simulator nichts mehr vom Topf, der Mensch sieht ihn aber noch stehen.
                var from = Kitchen.FindInLayout(command.FromStationId ?? command.TargetStationId!.Value)!.Placement;
                var position = _pot?.Position ?? OnBelt((from.X, from.Z));
                if (_pot is not null)
                    Kitchen.PutAway(_pot);
                _pot = new Pot { Position = position };
            }
            _pot!.At = null;
            Kitchen.Put(_pot, Layout.Id, _pot.Position);
        }
    }

    protected override void Work(StationCommand command, TimeSpan time)
    {
        if (command.Action == StationAction.TakePot)
            Finish();
        else if (Kitchen.FindInLayout(command.TargetStationId!.Value) is not { } target)
            Fail(Mark("Die Zielstation gibt es nicht mehr."));
        else if (command.Action == StationAction.MovePot)
            MovePot(_pot!, target, time);
        else if (command.Action == StationAction.MoveBox)
            MoveBox(Box!, target, time);
        else
            EmptyBox(Box!, target, time);
    }

    private void MovePot(Pot pot, LayoutStation target, TimeSpan time)
    {
        var staysOnBelt = target.Kind.HandsOver() || target.Kind == StationKind.Lift;
        var goal = staysOnBelt ? Before(target) : OnBelt((target.Placement.X, target.Placement.Z));
        Move(pot, goal, time);
        if (pot.Position != goal)
            return;
        if (!staysOnBelt)
            Kitchen.Place(pot, target.Id);
        Finish();
    }

    private void MoveBox(Box box, LayoutStation target, TimeSpan time)
    {
        Move(box, Before(target), time);
        if (box.Position == Before(target))
            Finish();
    }

    private void EmptyBox(Box box, LayoutStation target, TimeSpan time)
    {
        var isFull = box.Grams > 0;
        var goal = isFull ? target : Kitchen.FindInLayout(Current!.FromStationId!.Value) ?? target;   // Schrank weg: Dose bleibt beim Topf
        var stop = Before(goal);
        Move(box, stop, time);
        if (box.Position != stop)
            return;

        if (!isFull)
        {
            Finish();
            return;
        }

        box.IsTipping = true;
        _tipped += time;
        if (_tipped < TippingTime)
            return;
        Kitchen.PotAt(target.Id)?.Add(box.Grams, box.Temperature);
        (box.Grams, box.IsTipping) = (0, false);
    }

    // Ein Stück weiter Richtung Ziel: erst aufs Band schieben, dann das Band entlang, dann hinunter zum Ziel.
    private void Move(Cargo cargo, Point target, TimeSpan time)
    {
        var exit = OnBelt(Track.ClosestTo(target.X, target.Z));
        var load = MotorLoad.OnBelt(cargo.Kilograms, Layout.Placement.Width);
        _isPushing = false;
        for (; time > TimeSpan.Zero && cargo.Position != target; time -= Motor.Tick)
        {
            var seconds = Math.Min(Motor.Tick.TotalSeconds, time.TotalSeconds);
            var entry = OnBelt(Track.ClosestTo(cargo.Position.X, cargo.Position.Z));
            var isAtExit = entry.DistanceTo(exit) < 0.001;
            _isPushing = isAtExit || cargo.Position.DistanceTo(entry) >= 0.001;
            if (_isPushing)
            {
                cargo.Position = cargo.Position.Towards(isAtExit ? target : entry, PusherSpeed * seconds);
                continue;
            }

            var start = OnBelt(Track.Start);
            _isForward = start.DistanceTo(exit) > start.DistanceTo(cargo.Position);
            if (Drive.IsOverloaded(load))
            {
                _motor.Stop();
                BreakDown(Mark("Der Motor schafft das Gewicht nicht, das Band steht."));
                return;
            }
            cargo.Position = cargo.Position.Towards(exit, _motor.Move(Drive, load, cargo.Kilograms, cargo.Position.DistanceTo(exit), seconds));
        }
    }

    private Point Before(LayoutStation station) => Kitchen.HandoverPoint(Layout, station);   // auf dem Band, direkt davor
    private Point OnBelt((double X, double Z) place) => new(place.X, Surface, place.Z);
}
