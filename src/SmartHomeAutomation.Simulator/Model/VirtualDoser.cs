using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Gibt eine Zutat in den Topf, bis die Menge erreicht oder der Behälter leer ist.
internal sealed class VirtualDoser(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private decimal? _level = layout.Capacity;   // startet voll
    private decimal _dosed;

    protected override decimal? DosedSoFar => _dosed;

    public override StationState GetState() => base.GetState() with { Level = _level };

    protected override bool CanDo(StationCommand command) => command is { Action: StationAction.Dose, Amount: > 0 };
    protected override void Start(StationCommand command) => _dosed = 0;
    protected override void Refill() => _level = Layout.Capacity;

    protected override void Work(StationCommand command, TimeSpan time)
    {
        var portion = Math.Min(RatePerSecond * (decimal)time.TotalSeconds, command.Amount!.Value - _dosed);
        portion = Math.Min(portion, _level ?? portion);

        _dosed += portion;
        _level -= portion;
        Kitchen.PotAt(Layout.Id)?.Add((double)portion * Weight.GramsPer(Layout.Unit), filling: Weight.IsLiquid(Layout.Unit) ? Filling.Liquid : Filling.Dry);

        if (_dosed >= command.Amount)
            Finish();
        else if (_level <= 0)
            Fail(Mark("Der Behälter ist leer."));
    }

    protected override double Read(Signal signal) => signal switch
    {
        Signal.MotorSpeed => IsWorking ? 100 : 0,
        Signal.ScaleClock => IsWorking ? 1 : 0,
        Signal.ScaleData => (double)(_level ?? 0) * Weight.GramsPer(Layout.Unit),
        _ => 0
    };

    // Eine Pumpe schafft mehr als eine Förderschnecke.
    private decimal RatePerSecond => Layout.Unit switch
    {
        MeasuringUnit.Milliliter => 40,
        MeasuringUnit.Liter => 0.04m,
        MeasuringUnit.Gram => 10,
        MeasuringUnit.Kilogram => 0.01m,
        _ => 1
    };
}
