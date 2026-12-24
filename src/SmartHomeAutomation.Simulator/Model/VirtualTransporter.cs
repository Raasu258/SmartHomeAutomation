using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Das Band. Trägt immer nur eins: den Topf zu einer Station oder eine Dose zum Topf.
//
//   Topf:  Station → aufs Band ziehen → fahren → auf die nächste Station schieben
//   Dose:  steht schon auf dem Band → zum Topf fahren → auskippen → leer zurück zum Schrank oder Aufzug
//
// Wo etwas steht, bleibt bei Not-Aus und Störung gemerkt. Eine Wiederholung macht deshalb dort weiter, wo es stehen blieb.
internal sealed class VirtualTransporter(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private const double PusherSpeed = 0.2;                                       // m/s, eigener kleiner Antrieb
    private static readonly TimeSpan TippingTime = TimeSpan.FromSeconds(4);

    private readonly Motor _motor = new();
    private TimeSpan _tipped;
    private bool _isPushing;
    private bool _isForward;

    protected override bool NeedsPot => false;

    private MotorDrive Drive => Layout.Drive ?? MotorDrive.Default;
    private BeltTrack Track => BeltTrack.Of(Layout.Placement);
    private double Surface => BeltAccess.SurfaceOf(Layout.Placement);

    public override StationState GetState() => base.GetState() with { Motor = _motor.State };

    protected override double Read(Signal signal) => signal switch
    {
        Signal.MotorStep => StepperMotor.StepsPerSecond(_motor.Speed),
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
        { Action: StationAction.MovePot, TargetStationId: { } target } => Kitchen.FindInLayout(target) is not null,
        { Action: StationAction.EmptyBox, TargetStationId: { } target, FromStationId: not null } => Kitchen.FindInLayout(target) is not null,
        _ => false
    };

    protected override string? Missing(StationCommand command) => command.Action switch
    {
        StationAction.MovePot when Kitchen.Pot.HolderId != Layout.Id => Mark("Auf dem Band steht kein Topf."),
        StationAction.EmptyBox when Kitchen.Box?.HolderId != Layout.Id => Mark("Es steht keine Dose bereit."),
        StationAction.EmptyBox when Kitchen.Box!.Grams > 0 && Kitchen.PotAt != command.TargetStationId => Mark("Hier steht kein Topf."),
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
            (Kitchen.Pot.HolderId, Kitchen.Pot.Position) = (Layout.Id, OnBelt(Track.Start));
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
        var goal = OnBelt((target.Placement.X, target.Placement.Z));
        Move(Kitchen.Pot, goal, time);
        if (Kitchen.Pot.Position != goal)
            return;
        Kitchen.PotAt = target.Id;
        Finish();
    }

    private void EmptyBox(Box box, LayoutStation target, TimeSpan time)
    {
        var isFull = box.Grams > 0;
        var goal = isFull ? target : Kitchen.FindInLayout(Current!.FromStationId!.Value) ?? target;   // Schrank weg: Dose bleibt beim Topf
        var stop = OnBelt(Track.ClosestTo(goal.Placement.X, goal.Placement.Z));
        Move(box, stop, time);
        if (box.Position != stop)
            return;

        if (!isFull)
        {
            if (goal.Kind != StationKind.Lift)
                Kitchen.Box = null;   // zurück im Schrank. Beim Aufzug bleibt sie stehen, bis er sie holt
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

    private Point OnBelt((double X, double Z) place) => new(place.X, Surface, place.Z);
}
