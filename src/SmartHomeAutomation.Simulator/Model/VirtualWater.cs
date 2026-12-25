using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Wasser aus der Leitung. Eine Pumpe braucht es nicht, der Druck im Hausanschluss (etwa 3 bar) schiebt von selbst:
//
//   Hausanschluss → Absperrhahn → Magnetventil → Durchflussmesser → Auslauf über dem Topf
//                   (von Hand)    (nur zum       (zählt, was
//                                  Dosieren auf)  wirklich fließt)
//
// Dem Ventil allein darf man nicht glauben: Ob Wasser fließt, weiß nur der Durchflussmesser.
internal class VirtualWater(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private const double MainsPressure = 3;        // bar
    private const double GramsPerSecond = 100;     // 6 Liter pro Minute
    private const double LeakGramsPerSecond = 5;
    private static readonly TimeSpan NoFlowLimit = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan LeakLimit = TimeSpan.FromSeconds(2);

    private bool _hasPressure = true;
    private bool _leaks;
    private double _flow;              // Gramm pro Sekunde
    private TimeSpan _suspicious;      // wie lange schon nichts fließt, obwohl es sollte (oder umgekehrt)
    private decimal _dosed;

    protected override decimal? DosedSoFar => _dosed;
    protected virtual bool IsValveOpen => IsWorking;

    public override StationState GetState() => base.GetState() with
    {
        Pressure = _hasPressure ? MainsPressure : 0,
        Flow = Math.Round(_flow * 60 / 1000, 1)
    };

    protected override bool CanDo(StationCommand command) => command is { Action: StationAction.Dose, Amount: > 0 };
    protected override void Start(StationCommand command) => (_dosed, _suspicious) = (0, TimeSpan.Zero);

    protected override void Work(StationCommand command, TimeSpan time)
    {
        _flow = _hasPressure ? GramsPerSecond : 0;
        if (_flow == 0)
        {
            _suspicious += time;
            if (_suspicious >= NoFlowLimit)
                BreakDown(Mark("Es fließt kein Wasser: Absperrhahn zu oder kein Druck in der Leitung."));
            return;
        }

        _suspicious = TimeSpan.Zero;
        if (Pour(command, _flow, Layout.Unit, time))
        {
            _flow = 0;
            Finish();
        }
    }

    // Gießt ein Stück weiter in den Topf. true = die Menge ist erreicht.
    protected bool Pour(StationCommand command, double gramsPerSecond, MeasuringUnit? unit, TimeSpan time)
    {
        var gramsPerUnit = (decimal)Weight.GramsPer(unit);
        var portion = Math.Min((decimal)(gramsPerSecond * time.TotalSeconds) / gramsPerUnit, command.Amount!.Value - _dosed);
        _dosed += portion;
        Kitchen.PotAt(PotPlace(command))?.Add((double)(portion * gramsPerUnit), filling: command.Slot is null ? Filling.Water : Filling.Liquid);
        return _dosed >= command.Amount;
    }

    // Bei einem Leck sieht man es an den Leitungen: Valve ist 0, FlowMeter nicht.
    protected override double Read(Signal signal) => signal switch
    {
        Signal.Valve => IsValveOpen ? 1 : 0,
        Signal.FlowMeter => _flow * 60 / 1000 * 7.5,   // übliche Bauart YF-S201: 7,5 Impulse pro Sekunde je l/min
        Signal.PressureSensor => _hasPressure ? MainsPressure : 0,
        _ => 0
    };

    // Ventil zu, und trotzdem fließt etwas: Rohr undicht oder Ventil klemmt. Dann alles zu, bevor die Küche schwimmt.
    protected override void Idle(TimeSpan time)
    {
        _flow = _leaks && _hasPressure ? LeakGramsPerSecond : 0;
        _suspicious = _flow > 0 ? _suspicious + time : TimeSpan.Zero;
        if (_suspicious < LeakLimit)
            return;
        (_flow, _hasPressure) = (0, false);
        BreakDown(Mark("Leck: Wasser läuft, obwohl das Ventil zu ist. Die Leitung ist abgesperrt."));
    }

    protected override void Disturb(StationAction fault)
    {
        if (fault == StationAction.Leak)
            _leaks = true;
        else
            _hasPressure = false;
    }

    protected override void Repair() => (_hasPressure, _leaks, _suspicious) = (true, false, TimeSpan.Zero);
}
