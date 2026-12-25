using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Der Greifer an der Schiene über den Herden (siehe GripperRail):
//
//   über die Dose auf dem Band → hinunter, zugreifen → hoch → über den Topf → hinunter bis in die Öffnung → langsam kippen
//   → aufrichten → zurück aufs Band
//
// Er wiegt mit, was er hält. Deshalb kann er auch nur einen Teil ausschütten, zum Beispiel 150 g aus einem Behälter mit 1,5 kg.
// Bei Not-Aus hält er fest, was er hat. Die Wiederholung macht dort weiter und schüttet nur noch den Rest.
internal sealed class VirtualGripper(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private const double Speed = 0.3;              // m/s, in jede Richtung
    private const double DegreesPerSecond = 40;
    private const double PourAngle = 110;
    private const double StartsToPour = 50;        // ab dieser Neigung rutscht etwas heraus
    private const double GramsPerSecond = 40;
    private static readonly TimeSpan ClawTime = TimeSpan.FromSeconds(0.5);

    private readonly MoveList _moves = new();
    private (double Along, double Side, double Height) _position = (0, 0, GripperRail.TravelHeight);
    private double _tilt;                          // Grad. Das Vorzeichen sagt, zu welcher Seite
    private bool _isMoving;
    private bool _isPouring;
    private bool _isClawTested;
    private TimeSpan _clawed;

    protected override Guid PotPlace(StationCommand command) => command.TargetStationId!.Value;

    private Placement Rail => Layout.Placement;
    private Box? Held => Kitchen.CargoAt(Layout.Id) as Box;

    public override StationState GetState() => base.GetState() with
    {
        Gripper = new GripperState(Math.Round(_position.Along, 3), Math.Round(_position.Side, 3), Math.Round(_position.Height, 3), Held is not null || _isClawTested, _isPouring)
    };

    protected override bool CanDo(StationCommand command) =>
        command is { Action: StationAction.EmptyBox, TargetStationId: { } id } && command is { Amount: null } or { Amount: > 0, Unit: not null }
        && Kitchen.Belt is not null && Kitchen.FindInLayout(id) is { } hob && GripperRail.Reaches(Rail, hob.Placement);

    protected override string? Missing(StationCommand command) => (Held ?? Kitchen.CargoAt(Kitchen.Belt!.Id)) is Box ? null : Mark("Es steht keine Dose bereit.");

    protected override void Start(StationCommand command)
    {
        var (belt, hob) = (Kitchen.Belt!, Kitchen.FindInLayout(command.TargetStationId!.Value)!);
        var onBelt = Kitchen.HandoverPoint(belt, hob);
        var box = Held ?? (Box)Kitchen.CargoAt(belt.Id)!;
        box.ToPour ??= Math.Min(box.Grams, command.Amount is { } amount ? (double)amount * Weight.GramsPer(command.Unit) : box.Grams);

        var atBox = PositionOf(onBelt.X, onBelt.Y + GripperRail.GripHeight, onBelt.Z);
        var overPot = PositionOf(hob.Placement.X, hob.Placement.Y + hob.Placement.Height + GripperRail.PotRim + GripperRail.AboveRim, hob.Placement.Z);
        var towardsPot = Math.Sign(overPot.Side - atBox.Side);

        _moves.Clear();
        if (Held is null)
        {
            ThenGoTo(atBox);
            ThenUseClaw(() => Kitchen.Put(box, Layout.Id, box.Position));
        }
        _moves.Then(time => Tilt(0, time));   // nach einem Not-Aus hängt sie vielleicht noch schief
        if (box.ToPour > 0)
        {
            ThenGoTo(overPot);
            _moves.Then(time => Pour(box, hob, towardsPot * PourAngle, time));
            _moves.Then(time => Tilt(0, time));
        }
        ThenGoTo(atBox);
        ThenUseClaw(() =>
        {
            box.ToPour = null;
            Kitchen.Put(box, belt.Id, onBelt);
        });
        ThenGoTo(atBox with { Height = GripperRail.TravelHeight });
    }

    protected override void Work(StationCommand command, TimeSpan time)
    {
        _moves.Advance(time);
        if (Held is { } box)
        {
            var (x, z) = Footprint.ToRoom(_position.Along, _position.Side, Rail);
            box.Position = new Point(x, Rail.Y + _position.Height - GripperRail.GripHeight, z);
            box.Tilt = _tilt;
        }
        if (_moves.IsDone)
            Finish();
    }

    protected override void Idle(TimeSpan time) => (_isMoving, _isPouring, _isClawTested) = (false, false, false);

    // Erst hoch, dann hinüber, dann hinunter: Dazwischen stehen Karussell und Auslauf.
    private void ThenGoTo((double Along, double Side, double Height) target)
    {
        _moves.Then(time => GoTo(target, time));
    }

    private bool GoTo((double Along, double Side, double Height) target, TimeSpan time)
    {
        if (_position.Along == target.Along && _position.Side == target.Side)
            return MoveTo(target, time);
        if (MoveTo(_position with { Height = GripperRail.TravelHeight }, time))
            MoveTo(target with { Height = GripperRail.TravelHeight }, time);
        return false;
    }

    // Ruhestellung ist die Mitte der Schiene, oben. Hinunter geht es nur über dem Band, in der Mitte steht das Karussell im Weg.
    protected override bool MovePart(Signal part, bool isOut, TimeSpan time)
    {
        if (part == Signal.Claw)
        {
            _isClawTested = isOut;
            return true;
        }
        var home = (Along: 0.0, Side: 0.0, Height: GripperRail.TravelHeight);
        var overBelt = Kitchen.BeltPlacement is { } belt ? home with { Side = Footprint.ToLocal(Rail.X, belt.Z, Rail).Side } : home with { Side = GripperRail.MaxSide / 2 };
        return GoTo(!isOut ? home : part switch
        {
            Signal.MotorStep => home with { Along = Rail.Width / 2 - 0.05 },
            Signal.DepthStep => overBelt,
            _ => overBelt with { Height = GripperRail.TravelHeight - 0.2 }
        }, time);
    }

    private void ThenUseClaw(Action action)
    {
        _moves.ThenDo(() => _clawed = TimeSpan.Zero);
        _moves.Then(time => (_clawed += time) >= ClawTime);
        _moves.ThenDo(action);
    }

    private bool MoveTo((double Along, double Side, double Height) target, TimeSpan time)
    {
        var step = Speed * time.TotalSeconds;
        _position = (
            StepperMotor.Approach(_position.Along, target.Along, step), StepperMotor.Approach(_position.Side, target.Side, step),
            StepperMotor.Approach(_position.Height, target.Height, step));
        _isMoving = _position != target;
        return !_isMoving;
    }

    private bool Tilt(double angle, TimeSpan time)
    {
        _tilt = StepperMotor.Approach(_tilt, angle, DegreesPerSecond * time.TotalSeconds);
        return _tilt == angle;
    }

    // Kippt weiter, bis genug im Topf ist. Die Waage im Greifer sagt, wie viel schon draußen ist.
    private bool Pour(Box box, LayoutStation hob, double angle, TimeSpan time)
    {
        Tilt(angle, time);
        _isPouring = Math.Abs(_tilt) >= StartsToPour;
        if (!_isPouring)
            return false;

        var portion = Math.Min(GramsPerSecond * time.TotalSeconds, box.ToPour!.Value);
        box.Grams -= portion;
        box.ToPour -= portion;
        Kitchen.PotAt(hob.Id)?.Add(portion, box.Temperature, box.Filling);
        _isPouring = box.ToPour > 0;
        return !_isPouring;
    }

    private (double Along, double Side, double Height) PositionOf(double x, double y, double z)
    {
        var (along, side) = Footprint.ToLocal(x, z, Rail);
        return (along, side, y - Rail.Y);
    }

    protected override double Read(Signal signal) => signal switch
    {
        Signal.MotorStep or Signal.HeightStep or Signal.DepthStep => _isMoving ? StepperMotor.StepsPerSecond(Speed) : 0,
        Signal.MotorEnable => IsWorking ? 1 : 0,
        Signal.Claw => Held is not null || _isClawTested ? 1 : 0,
        Signal.Tilt => Math.Abs(_tilt),
        Signal.ScaleClock => IsWorking ? 1 : 0,
        Signal.ScaleData => Held?.Grams ?? 0,
        _ => 0
    };
}
