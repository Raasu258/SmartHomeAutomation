using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Das Gewürzkarussell: Ein Motor dreht den richtigen Behälter nach vorne, ein zweiter dreht dessen Dosierschnecke. Mehr
// Gewürze brauchen deshalb keine weiteren Motoren.
//
// Wie viel noch da ist und an welchem Platz, weiß die Steuerung (Station.Contents), wie bei den Schränken.
internal sealed class VirtualSpiceRack(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private const double GramsPerSecond = 2;   // langsam, dafür auf das Gramm genau

    private readonly Turntable _carousel = new();
    private readonly Arm _arm = new();
    private decimal _dosed;
    private bool _isDosing;

    protected override decimal? DosedSoFar => _dosed;
    protected override Guid PotPlace(StationCommand command) => command.TargetStationId!.Value;

    public override StationState GetState() => base.GetState() with { Rail = Math.Round(_carousel.Position, 2), Arm = Math.Round(_arm.Angle) };

    protected override bool CanDo(StationCommand command) =>
        command is { Action: StationAction.Dose, Amount: > 0, Unit: not null, Slot: > 0, TargetStationId: { } hob } && Kitchen.FindInLayout(hob) is not null;

    protected override void Start(StationCommand command) => (_dosed, _isDosing) = (0, false);

    protected override void Work(StationCommand command, TimeSpan time)
    {
        if (Kitchen.FindInLayout(command.TargetStationId!.Value) is not { } hob)
        {
            Fail(Mark("Die Zielstation gibt es nicht mehr."));
            return;
        }

        // Ein & statt &&: Karussell und Arm bewegen sich gleichzeitig.
        _isDosing = _carousel.MoveTo(command.Slot!.Value, Math.Max(Carousel.SpicePlaces, command.Slot.Value), time)
                    & _arm.MoveTo(SwingArm.AngleTo(hob.Placement, Layout.Placement), time);
        if (!_isDosing)
            return;

        var gramsPerUnit = Weight.GramsPer(command.Unit);
        var portion = Math.Min((decimal)(GramsPerSecond / gramsPerUnit * time.TotalSeconds), command.Amount!.Value - _dosed);
        _dosed += portion;
        Kitchen.PotAt(hob.Id)?.Add((double)portion * gramsPerUnit);
        if (_dosed >= command.Amount)
            Finish();
    }

    protected override bool MovePart(Signal part, bool isOut, TimeSpan time) => part switch
    {
        Signal.Arm => _arm.MoveTo(isOut ? Kitchen.TestDirection(Layout.Placement).Angle : SwingArm.Parked, time),
        _ => _carousel.MoveTo(isOut ? 1 + Carousel.SpicePlaces / 2 : 1, Carousel.SpicePlaces, time)   // halb herum
    };

    protected override void Idle(TimeSpan time)
    {
        _isDosing = false;
        _carousel.Stop();
        _arm.MoveTo(SwingArm.Parked, time);
    }

    protected override double Read(Signal signal) => signal switch
    {
        Signal.MotorStep => _carousel.IsMoving ? StepperMotor.StepsPerSecond(Carousel.Speed) : 0,
        Signal.MotorDirection => _carousel.IsForward ? 1 : 0,
        Signal.MotorEnable => _carousel.IsMoving ? 1 : 0,
        Signal.HomeSwitch => (int)Math.Round(_carousel.Position) == 1 ? 1 : 0,
        Signal.MotorSpeed => _isDosing ? 100 : 0,
        Signal.Arm => _arm.Angle,
        _ => 0
    };
}
