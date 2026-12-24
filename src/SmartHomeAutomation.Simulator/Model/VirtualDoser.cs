using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Gibt eine Zutat in den Topf, bis die Menge erreicht oder der Behälter leer ist.
internal sealed class VirtualDoser(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private decimal? _level = layout.Capacity;   // startet voll. null = Festanschluss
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
        Kitchen.Pot.Add((double)portion * GramsPerUnit);

        if (_dosed >= command.Amount)
            Finish();
        else if (_level <= 0)
            Fail(Mark("Der Behälter ist leer."));
    }

    // Eine Pumpe schafft mehr als eine Förderschnecke.
    private decimal RatePerSecond => Layout.Unit switch
    {
        MeasuringUnit.Milliliter => 40,
        MeasuringUnit.Liter => 0.04m,
        MeasuringUnit.Gram => 10,
        MeasuringUnit.Kilogram => 0.01m,
        _ => 1
    };

    // Ein Milliliter wiegt hier immer ein Gramm. Für die Wärme im Topf ist das genau genug.
    private double GramsPerUnit => Layout.Unit is MeasuringUnit.Liter or MeasuringUnit.Kilogram ? 1000 : 1;
}
