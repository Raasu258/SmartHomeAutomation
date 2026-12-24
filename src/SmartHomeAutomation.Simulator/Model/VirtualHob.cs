using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Heizt bis zur Zieltemperatur (mit command.Power, sonst voll) und hält sie dann. Die Zeit zählt erst ab da.
internal sealed class VirtualHob(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private const double Watt = 1600;       // 2000 W Herdplatte, etwa 80 % kommen im Topf an
    private const double Tolerance = 0.5;   // °C

    private TimeSpan _held;
    private bool _reached;
    private double _power;   // %, gerade eingeschaltet

    public override StationState GetState() =>
        base.GetState() with { Temperature = HasPot ? Math.Round(Kitchen.Pot.Temperature, 1) : null };

    protected override bool CanDo(StationCommand command) =>
        command is { Action: StationAction.Heat, TargetTemperature: not null, Seconds: >= 0 };

    protected override void Start(StationCommand command) => (_held, _reached) = (TimeSpan.Zero, false);

    protected override void Work(StationCommand command, TimeSpan time)
    {
        // Einfacher Zweipunktregler wie im Backofen: zu kalt = an, sonst aus.
        var tooCold = Kitchen.Pot.Temperature < command.TargetTemperature!.Value;
        _power = tooCold ? command.Power ?? 100 : 0;
        Kitchen.Pot.Advance(Watt * _power / 100, time.TotalSeconds);

        _reached |= Kitchen.Pot.Temperature >= command.TargetTemperature - Tolerance;
        if (_reached)
            _held += time;
        if (_reached && _held >= TimeSpan.FromSeconds(command.Seconds!.Value))
            Finish();
    }

    protected override void Idle(TimeSpan time) => _power = 0;

    protected override double Read(Signal signal) => signal switch
    {
        Signal.Heater => IsWorking ? _power : 0,
        Signal.TemperatureSensor => HasPot ? Kitchen.Pot.Temperature : Pot.RoomTemperature,
        _ => 0
    };

    private bool HasPot => !Kitchen.KnowsPotPosition || Kitchen.PotAt == Layout.Id;
}
