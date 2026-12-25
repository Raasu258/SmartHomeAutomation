using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Das Gewürzkarussell. Pulver rutscht nicht durch ein Rohr, und Dampf macht es klebrig. Deshalb fährt es im Löffel zum Topf:
//
//   Behälter dreht sich über den Löffel → dessen Schnecke füllt ihn, bis die Waage stimmt → Arm über den Topf → Löffel umdrehen,
//   zweimal klopfen → zurück unter die Behälter
//
// Ein Motor dreht den Teller, ein zweiter die Schnecke des Behälters, der gerade vorne ist. Mehr Gewürze brauchen keine weiteren.
//
// Wie viel noch da ist und an welchem Platz, weiß die Steuerung (Station.Contents), wie bei den Schränken.
internal sealed class VirtualSpiceRack(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private const double GramsPerSecond = 2;       // langsam, dafür genau
    private const double FallsOutPerSecond = 8;
    private const double DegreesPerSecond = 240;
    private const double Upended = 180;
    private const double StartsToFall = 90;
    private static readonly TimeSpan Knock = TimeSpan.FromSeconds(0.25);
    private const int Knocks = 4;                  // zweimal hin und zurück

    private readonly Turntable _carousel = new();
    private readonly Arm _arm = new(Carousel.SpoonParked);
    private readonly MoveList _moves = new();
    private decimal _dosed;
    private (decimal Amount, double GramsPerUnit, int Slot) _spoon;
    private double _tilt;
    private bool _isFilling;
    private bool _isFalling;
    private TimeSpan _knocked;

    protected override decimal? DosedSoFar => _dosed;
    protected override Guid PotPlace(StationCommand command) => command.TargetStationId!.Value;

    private double SpoonGrams => (double)_spoon.Amount * _spoon.GramsPerUnit;

    public override StationState GetState() => base.GetState() with
    {
        Rail = Math.Round(_carousel.Position, 2),
        Arm = Math.Round(_arm.Angle),
        Spoon = new SpoonState(Math.Round(_tilt), Math.Round(SpoonGrams, 1), _isFilling, _isFalling)
    };

    protected override bool CanDo(StationCommand command) =>
        command is { Action: StationAction.Dose, Amount: > 0, Unit: not null, Slot: > 0, TargetStationId: { } hob } && Kitchen.FindInLayout(hob) is not null;

    // Nach einem Not-Aus ist der Löffel vielleicht noch voll. Dasselbe Gewürz macht damit weiter, ein anderes käme mit hinein.
    protected override string? Missing(StationCommand command) => _spoon.Amount > 0 && _spoon.Slot != command.Slot
        ? Mark("Im Löffel ist noch ein anderes Gewürz. Ausleeren und die Störung beheben.")
        : null;

    protected override void Repair() => _spoon = default;

    protected override void Start(StationCommand command)
    {
        _dosed = 0;
        _moves.Clear();
        var (slot, amount, gramsPerUnit) = (command.Slot!.Value, command.Amount!.Value, Weight.GramsPer(command.Unit));
        var fitsIn = (decimal)(Carousel.MaxInSpoon / gramsPerUnit);
        for (var rest = amount; rest > 0; rest -= fitsIn)   // mehr als ein Löffel: mehrmals
        {
            // Ein & statt &&: Karussell und Arm bewegen sich gleichzeitig.
            _moves.Then(time => _carousel.MoveTo(slot, Math.Max(Carousel.SpicePlaces, slot), time) & GoHome(time));
            _moves.Then(time => Fill(Math.Min(fitsIn, amount - _dosed), gramsPerUnit, slot, time));
            _moves.Then(time => Kitchen.FindInLayout(command.TargetStationId!.Value) is { } hob
                                && _arm.MoveTo(SwingArm.AngleTo(hob.Placement, Layout.Placement), time));
            _moves.Then(time => TipOut(command.TargetStationId!.Value, time));
            _moves.Then(KnockOut);
            _moves.Then(time => Tilt(0, time));
        }
    }

    protected override void Work(StationCommand command, TimeSpan time)
    {
        if (Kitchen.FindInLayout(command.TargetStationId!.Value) is null)
        {
            Fail(Mark("Die Zielstation gibt es nicht mehr."));
            return;
        }
        _moves.Advance(time);
        if (_moves.IsDone)
            Finish();
    }

    private bool Fill(decimal goal, double gramsPerUnit, int slot, TimeSpan time)
    {
        var amount = Math.Min(goal, _spoon.Amount + (decimal)(GramsPerSecond / gramsPerUnit * time.TotalSeconds));
        _isFilling = amount > _spoon.Amount;
        _spoon = (Math.Max(amount, _spoon.Amount), gramsPerUnit, slot);
        if (_spoon.Amount < goal)
            return false;
        _isFilling = false;
        return true;
    }

    private bool TipOut(Guid hobId, TimeSpan time)
    {
        var isUpended = Tilt(Upended, time);
        if (_tilt < StartsToFall)
            return false;
        var portion = Math.Min(_spoon.Amount, (decimal)(FallsOutPerSecond / _spoon.GramsPerUnit * time.TotalSeconds));
        _spoon.Amount -= portion;
        _dosed += portion;
        Kitchen.PotAt(hobId)?.Add((double)portion * _spoon.GramsPerUnit);
        _isFalling = true;
        _knocked = TimeSpan.Zero;
        return isUpended && _spoon.Amount == 0;
    }

    // Was noch klebt, fällt vom Klopfen herunter.
    private bool KnockOut(TimeSpan time)
    {
        _knocked += time;
        _tilt = (int)(_knocked / Knock) % 2 == 0 ? Upended : Upended - 25;
        _isFalling = _knocked < Knock * Knocks;
        return !_isFalling;
    }

    private bool Tilt(double angle, TimeSpan time)
    {
        _tilt = StepperMotor.Approach(_tilt, angle, DegreesPerSecond * time.TotalSeconds);
        return _tilt == angle;
    }

    // Erst aufrichten, dann schwenken, sonst rieselt es unterwegs.
    private bool GoHome(TimeSpan time) => Tilt(0, time) && _arm.MoveTo(Carousel.SpoonParked, time);

    protected override bool MovePart(Signal part, bool isOut, TimeSpan time) => part switch
    {
        Signal.MotorStep => _carousel.MoveTo(isOut ? 1 + Carousel.SpicePlaces / 2 : 1, Carousel.SpicePlaces, time),   // halb herum
        _ when !isOut => GoHome(time),
        Signal.Tilt => SwingOut(time) && Tilt(Upended, time),
        _ => SwingOut(time)
    };

    private bool SwingOut(TimeSpan time) => _arm.MoveTo(Kitchen.TestDirection(Layout.Placement).Angle, time);

    protected override void Idle(TimeSpan time)
    {
        (_isFilling, _isFalling) = (false, false);
        _carousel.Stop();
        GoHome(time);
    }

    protected override double Read(Signal signal) => signal switch
    {
        Signal.MotorStep => _carousel.IsMoving ? StepperMotor.StepsPerSecond(Carousel.Speed) : 0,
        Signal.MotorDirection => _carousel.IsForward ? 1 : 0,
        Signal.MotorEnable => _carousel.IsMoving ? 1 : 0,
        Signal.HomeSwitch => (int)Math.Round(_carousel.Position) == 1 ? 1 : 0,
        Signal.MotorSpeed => _isFilling ? 100 : 0,
        Signal.Arm => _arm.Angle,
        Signal.Tilt => _tilt,
        Signal.ScaleClock => IsWorking ? 1 : 0,
        Signal.ScaleData => SpoonGrams,
        _ => 0
    };
}
