using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Das Band. Trägt immer nur eins: einen Topf zu einer Station oder eine Dose zum Topf. Andere Töpfe stehen derweil auf ihren
// Stationen und sind nicht im Weg.
//
//   Topf:  Schieber fährt hin, Magnet an → von der Station aufs Band ziehen → fahren → auf die nächste Station schieben → Magnet aus
//   Dose:  steht schon auf dem Band → zum Topf fahren → auskippen → leer zu Schrank, Aufzug oder Spülmaschine
//
// Was in einen Schrank, den Aufzug oder die Spülmaschine soll, bleibt davor auf dem Band stehen. Hereinholen müssen sie es selbst.
//
// Wo etwas steht, bleibt bei Not-Aus und Störung gemerkt. Eine Wiederholung macht deshalb dort weiter, wo es stehen blieb.
internal sealed class VirtualTransporter(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private static readonly TimeSpan TippingTime = TimeSpan.FromSeconds(4);

    private readonly Motor _motor = new();
    private readonly MoveList _moves = new();
    private Pot? _pot;          // wird gerade gefahren
    private TimeSpan _tipped;
    private bool _isForward;

    // Der Schieber, siehe BeltSlider
    private double _sliderAlong;
    private double _reach;
    private int _side = 1;
    private bool _isHolding;
    private bool _isSliding;
    private bool _isReaching;

    protected override bool NeedsPot => false;

    private MotorDrive Power => Layout.Drive ?? MotorDrive.Default;
    private BeltTrack Track => BeltTrack.Of(Layout.Placement);
    private Box? Box => Kitchen.CargoAt(Layout.Id) as Box;

    // Bei einer Wiederholung steht er schon auf dem Band, sonst noch auf seiner Station.
    private Pot? FindPot(StationCommand command) =>
        Kitchen.CargoAt(Layout.Id) as Pot ?? (command.FromStationId is { } from ? Kitchen.PotAt(from) : null);

    private double Surface => BeltAccess.SurfaceOf(Layout.Placement);

    public override StationState GetState() => base.GetState() with
    {
        Motor = _motor.State,
        Slider = new SliderState(Math.Round(_sliderAlong, 3), Math.Round(_reach, 3), _side, _isHolding)
    };

    protected override double Read(Signal signal) => signal switch
    {
        Signal.MotorStep => StepperMotor.StepsPerSecond(_motor.Speed),
        Signal.MotorDirection => _isForward ? 1 : 0,
        Signal.MotorEnable => _motor.Speed > 0 ? 1 : 0,
        Signal.Pusher => _isReaching ? 1 : 0,
        Signal.SliderStep => _isSliding ? StepperMotor.StepsPerSecond(BeltSlider.Speed) : 0,
        Signal.Magnet => _isHolding ? 1 : 0,
        Signal.Tipper => Box is { IsTipping: true } ? 1 : 0,
        Signal.EndStop => Kitchen.Pots.Any(p => !p.IsLoose) ? 1 : 0,
        _ => 0
    };

    protected override void Idle(TimeSpan time)
    {
        _motor.Stop();
        (_isSliding, _isReaching) = (false, false);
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
            PlanMove(_pot, Kitchen.FindInLayout(command.TargetStationId!.Value)!);
        }
    }

    protected override void Work(StationCommand command, TimeSpan time)
    {
        if (command.Action == StationAction.TakePot)
            Finish();
        else if (Kitchen.FindInLayout(command.TargetStationId!.Value) is not { } target)
            Fail(Mark("Die Zielstation gibt es nicht mehr."));
        else if (command.Action == StationAction.MovePot)
            MovePot(time);
        else if (command.Action == StationAction.MoveBox)
            MoveBox(Box!, target, time);
        else
            EmptyBox(Box!, target, time);
    }

    protected override bool MovePart(Signal part, bool isOut, TimeSpan time)
    {
        switch (part)
        {
            case Signal.SliderStep:
                return Reach(0, time) && SlideTo(isOut ? Layout.Placement.Width / 2 - 0.1 : 0, time);
            case Signal.Pusher:
                return Reach(isOut ? BeltSlider.Home : 0, time);   // bis zur Mitte des Bands
            case Signal.Magnet:
                _isHolding = isOut;
                return true;
        }
        if (!isOut)
        {
            _motor.Stop();
            return true;
        }
        _isForward = true;
        var load = MotorLoad.OnBelt(0, Layout.Placement.Width);
        for (; time > TimeSpan.Zero; time -= Motor.Tick)
            _motor.Move(Power, load, loadKg: 0, distance: 1, Math.Min(Motor.Tick.TotalSeconds, time.TotalSeconds));
        return true;
    }

    private void PlanMove(Pot pot, LayoutStation target)
    {
        _moves.Clear();
        _isHolding = false;
        var staysOnBelt = target.Kind.HandsOver() || target.Kind == StationKind.Lift;
        var (entry, exit) = (OnBelt(Track.ClosestTo(pot.Position.X, pot.Position.Z)), OnBelt(Track.ClosestTo(target.Placement.X, target.Placement.Z)));
        var isOnBelt = pot.Position.DistanceTo(entry) < 0.001;

        // Nach einem Not-Aus steht er vielleicht schon halb auf der Station, zu der er soll. Dann geht es einfach weiter.
        if (!isOnBelt && (staysOnBelt || entry.DistanceTo(exit) >= 0.001))
        {
            ThenGrab(pot, pot.Position);
            _moves.Then(time => Slide(pot, entry, time));
        }
        _moves.Then(time => Drive(pot, exit, time));
        if (!staysOnBelt)
        {
            var goal = OnBelt((target.Placement.X, target.Placement.Z));
            ThenGrab(pot, goal);
            _moves.Then(time => Slide(pot, goal, time));
            _moves.ThenDo(() => Kitchen.Place(pot, target.Id));
        }
        _moves.ThenDo(() => _isHolding = false);
        _moves.Then(time => Reach(0, time));
    }

    private void MovePot(TimeSpan time)
    {
        _moves.Advance(time);
        if (_isHolding)
            (_sliderAlong, _reach) = (SideOf(_pot!.Position).Along, ReachTo(_pot.Position));
        if (_moves.IsDone)
            Finish();
    }

    // ---- Schieber ----

    // Auf die Seite gegenüber von station fahren, Arm bis an den Topf, Magnet an.
    private void ThenGrab(Pot pot, Point station)
    {
        var side = SideOf(station).Side > 0 ? -1 : 1;
        _moves.Then(time => _isHolding && _side == side || Reach(0, time));
        _moves.Then(time =>
        {
            if (_isHolding && _side == side)
                return true;
            (_isHolding, _side) = (false, side);
            return SlideTo(SideOf(pot.Position).Along, time);
        });
        _moves.Then(time => _isHolding || Reach(ReachTo(pot.Position), time));
        _moves.ThenDo(() => _isHolding = true);
    }

    private bool SlideTo(double along, TimeSpan time)
    {
        _sliderAlong = StepperMotor.Approach(_sliderAlong, along, BeltSlider.Speed * time.TotalSeconds);
        _isSliding = _sliderAlong != along;
        return !_isSliding;
    }

    private bool Reach(double reach, TimeSpan time)
    {
        _reach = StepperMotor.Approach(_reach, reach, BeltSlider.ArmSpeed * time.TotalSeconds);
        _isReaching = _reach != reach;
        return !_isReaching;
    }

    // Quer über den Rand des Bands, der Magnet hält den Topf.
    private bool Slide(Pot pot, Point target, TimeSpan time)
    {
        pot.Position = pot.Position.Towards(target, BeltSlider.ArmSpeed * time.TotalSeconds);
        _isReaching = pot.Position != target;
        return !_isReaching;
    }

    private double ReachTo(Point pot) => BeltSlider.Home - (_side * SideOf(pot).Side + BeltSlider.PotRadius);

    private (double Along, double Side) SideOf(Point point) => Footprint.ToLocal(point.X, point.Z, Layout.Placement);

    // ---- Dosen ----

    private void MoveBox(Box box, LayoutStation target, TimeSpan time)
    {
        if (Drive(box, Before(target), time))
            Finish();
    }

    private void EmptyBox(Box box, LayoutStation target, TimeSpan time)
    {
        var isFull = box.Grams > 0;
        var goal = isFull ? target : Kitchen.FindInLayout(Current!.FromStationId!.Value) ?? target;   // Schrank weg: Dose bleibt beim Topf
        var stop = Before(goal);
        if (!Drive(box, stop, time))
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
        Kitchen.PotAt(target.Id)?.Add(box.Grams, box.Temperature, box.Filling);
        (box.Grams, box.IsTipping) = (0, false);
    }

    // Das Band läuft, bis cargo bei exit steht. true = ist da
    private bool Drive(Cargo cargo, Point exit, TimeSpan time)
    {
        var load = MotorLoad.OnBelt(cargo.Kilograms, Layout.Placement.Width);
        for (; time > TimeSpan.Zero && cargo.Position != exit; time -= Motor.Tick)
        {
            var seconds = Math.Min(Motor.Tick.TotalSeconds, time.TotalSeconds);
            var start = OnBelt(Track.Start);
            _isForward = start.DistanceTo(exit) > start.DistanceTo(cargo.Position);
            if (Power.IsOverloaded(load))
            {
                _motor.Stop();
                BreakDown(Mark("Der Motor schafft das Gewicht nicht, das Band steht."));
                return false;
            }
            cargo.Position = cargo.Position.Towards(exit, _motor.Move(Power, load, cargo.Kilograms, cargo.Position.DistanceTo(exit), seconds));
        }
        return cargo.Position == exit;
    }

    private Point Before(LayoutStation station) => Kitchen.HandoverPoint(Layout, station);   // auf dem Band, direkt davor
    private Point OnBelt((double X, double Z) place) => new(place.X, Surface, place.Z);
}
