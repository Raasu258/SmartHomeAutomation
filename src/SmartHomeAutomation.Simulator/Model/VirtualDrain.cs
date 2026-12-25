using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Der Abgießer (siehe DrainArm):
//
//   Sieb aus dem Becken → über den Topf → auf den Boden → pumpen, bis Luft kommt → zurück ins Becken → heiß spülen
//
//   Sieb → Schlauch → Drucksensor → Schlauchpumpe → Abfluss
//
// Wann der Topf leer ist, sagt der Drucksensor: Solange Wasser kommt, muss die Pumpe saugen. Zieht das Sieb Luft, ist der
// Unterdruck weg. Ist es verstopft, wird er viel größer. Dann läuft die Pumpe kurz rückwärts und bläst es frei.
//
// Der Topf ist schon fertig, sobald das Sieb zurück im Becken ist. Gespült wird danach, der Herd muss nicht darauf warten.
internal sealed class VirtualDrain(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private const double Speed = 0.15;             // m/s, Arm und Sieb
    private const double PumpingPressure = -0.1;   // bar
    private const double CloggedPressure = -0.6;
    private static readonly TimeSpan RinseTime = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan ClogLimit = TimeSpan.FromSeconds(15);

    private readonly Arm _arm = new();
    private double _reach = DrainArm.Parked;
    private double _height = DrainArm.InBasin;
    private (bool Reach, bool Height) _moving;

    private bool _isReady;           // sauber, und für diesen Befehl unterwegs
    private bool _isEmpty;           // der Topf
    private bool _isClogged;
    private TimeSpan _blocked;       // so lange kommt schon nichts durch das Sieb
    private TimeSpan _toRinse;
    private double _pressure;        // vor der Pumpe
    private double _flow;            // Gramm pro Sekunde. Negativ = die Pumpe läuft rückwärts
    private bool _isRinsing;

    protected override Guid PotPlace(StationCommand command) => command.TargetStationId!.Value;

    public override StationState GetState() => base.GetState() with
    {
        Arm = Math.Round(_arm.Angle),
        Strainer = new StrainerState(Math.Round(_reach, 3), Math.Round(_height, 3), _flow > 0, _isRinsing),
        Flow = Math.Round(Math.Max(0, _flow) * 60 / 1000, 1)
    };

    protected override bool CanDo(StationCommand command) =>
        command is { Action: StationAction.Drain, TargetStationId: { } id } && Kitchen.FindInLayout(id) is { } hob
        && DrainArm.Reaches(Layout.Placement, hob.Placement);

    protected override string? Missing(StationCommand command) => Kitchen.PotAt(PotPlace(command))?.Temperature > DrainArm.Hottest
        ? Mark("Das Wasser ist zu heiß zum Abpumpen, es würde im Schlauch verdampfen. Etwas kaltes Wasser zugeben.")
        : null;

    protected override void Start(StationCommand command) => (_isReady, _isEmpty, _blocked) = (false, false, TimeSpan.Zero);

    protected override void Work(StationCommand command, TimeSpan time)
    {
        if (Kitchen.FindInLayout(PotPlace(command)) is not { } hob || Kitchen.PotAt(hob.Id) is not { } pot)
        {
            Fail(Mark("Hier steht kein Topf."));
            return;
        }

        // Hängt noch etwas vom letzten Topf im Sieb, darf es nicht in diesen.
        if (!_isReady && !CleanUp(time))
            return;
        _isReady = true;

        if (_isEmpty)
        {
            if (Park(time))
                Finish();
            return;
        }
        var floor = hob.Placement.Y + hob.Placement.Height + DrainArm.AbovePotFloor - Layout.Placement.Y;
        if (MoveTo(SwingArm.AngleTo(hob.Placement, Layout.Placement), SwingArm.DistanceTo(hob.Placement, Layout.Placement), floor, time))
            Pump(pot, time);
    }

    protected override bool MovePart(Signal part, bool isOut, TimeSpan time)
    {
        var (angle, reach) = Kitchen.TestDirection(Layout.Placement);
        switch (part)
        {
            case Signal.MotorStep or Signal.Valve:   // Beim Spülen pumpt sie mit, sonst liefe das Becken über
                if (!Park(time))
                    return false;
                (_flow, _isRinsing) = (isOut ? DrainArm.GramsPerSecond : 0, isOut && part == Signal.Valve);
                return true;
            case var _ when !isOut:
                return Park(time);
            case Signal.HeightStep:
                return MoveTo(SwingArm.Parked, DrainArm.Parked, DrainArm.Raised, time);
            default:
                return MoveTo(angle, part == Signal.DepthStep ? reach : DrainArm.Parked, DrainArm.Raised, time);
        }
    }

    protected override void Idle(TimeSpan time)
    {
        StopPump();
        if (time > TimeSpan.Zero)
            CleanUp(time);
    }

    protected override void Disturb(StationAction fault) => _isClogged |= fault == StationAction.Clog;
    protected override void Repair() => (_isClogged, _blocked) = (false, TimeSpan.Zero);

    private void Pump(Pot pot, TimeSpan time)
    {
        _toRinse = RinseTime;
        if (_isClogged)
        {
            _blocked += time;
            var isBlowing = _blocked.TotalSeconds % 5 >= 3;   // drei Sekunden saugen, zwei freiblasen
            (_flow, _pressure) = isBlowing ? (-DrainArm.GramsPerSecond, 0.0) : (0.0, CloggedPressure);
            if (_blocked >= ClogLimit)
                BreakDown(Mark("Das Sieb ist verstopft. Herausnehmen und reinigen."));
            return;
        }

        var pumped = pot.Drain(Math.Min(DrainArm.GramsPerSecond * time.TotalSeconds, Math.Max(0, pot.Liquid - DrainArm.LeftInPot)));
        (_flow, _pressure) = (DrainArm.GramsPerSecond, PumpingPressure);
        if (pumped > 0)
            return;
        StopPump();
        _isEmpty = true;
    }

    private void StopPump() => (_flow, _pressure, _isRinsing, _moving) = (0, 0, false, (false, false));

    // Zurück ins Becken und dort spülen: Heißes Wasser läuft von oben über das Sieb, und die Pumpe zieht es durch den Schlauch.
    // Zwischen Hahn und Becken ist Luft, so kann nichts Schmutziges in die Trinkwasserleitung kommen. true = sauber
    private bool CleanUp(TimeSpan time)
    {
        if (!Park(time))
            return false;
        _isRinsing = _toRinse > TimeSpan.Zero;
        (_flow, _pressure) = _isRinsing ? (DrainArm.GramsPerSecond, PumpingPressure) : (0.0, 0.0);
        _toRinse -= _isRinsing ? time : TimeSpan.Zero;
        return !_isRinsing;
    }

    private bool Park(TimeSpan time) => MoveTo(SwingArm.Parked, DrainArm.Parked, DrainArm.InBasin, time);

    // Erst hoch, dann einfahren, schwenken, ausfahren und hinunter. So stößt das Sieb weder an den Topf noch ans Karussell.
    private bool MoveTo(double angle, double reach, double height, TimeSpan time)
    {
        var step = Speed * time.TotalSeconds;
        _moving = (false, false);
        if (_arm.Angle == angle && _reach == reach)
        {
            _moving.Height = _height != height;
            _height = StepperMotor.Approach(_height, height, step);
            return !_moving.Height;
        }

        if (_height != DrainArm.Raised)
            (_height, _moving.Height) = (StepperMotor.Approach(_height, DrainArm.Raised, step), true);
        else if (_arm.Angle != angle && _reach != DrainArm.Parked)
            (_reach, _moving.Reach) = (StepperMotor.Approach(_reach, DrainArm.Parked, step), true);
        else if (_arm.Angle != angle)
            _arm.MoveTo(angle, time);
        else
            (_reach, _moving.Reach) = (StepperMotor.Approach(_reach, reach, step), true);
        return false;
    }

    protected override double Read(Signal signal) => signal switch
    {
        Signal.MotorStep => _pressure != 0 || _flow != 0 ? DrainArm.GramsPerSecond * StepsPerGram : 0,
        Signal.MotorDirection => _flow < 0 ? 1 : 0,
        Signal.MotorEnable => _flow != 0 || _pressure != 0 ? 1 : 0,
        Signal.Arm => _arm.Angle,
        Signal.DepthStep => _moving.Reach ? StepperMotor.StepsPerSecond(Speed) : 0,
        Signal.DepthHomeSwitch => _reach == DrainArm.Parked ? 1 : 0,
        Signal.HeightStep => _moving.Height ? StepperMotor.StepsPerSecond(Speed) : 0,
        Signal.HeightHomeSwitch => _height == DrainArm.Raised ? 1 : 0,
        Signal.PressureSensor => _pressure,
        Signal.Valve => _isRinsing ? 1 : 0,
        _ => 0
    };

    // Eine Umdrehung der Pumpe fördert etwa 8 ml, der Motor braucht dafür 1600 Schritte.
    private const double StepsPerGram = 200;
}
