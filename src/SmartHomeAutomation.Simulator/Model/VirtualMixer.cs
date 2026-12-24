using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

internal sealed class VirtualMixer(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private TimeSpan _mixed;

    protected override bool CanDo(StationCommand command) => command is { Action: StationAction.Mix, Seconds: >= 0 };
    protected override void Start(StationCommand command) => _mixed = TimeSpan.Zero;

    protected override void Work(StationCommand command, TimeSpan time)
    {
        _mixed += time;
        if (_mixed >= TimeSpan.FromSeconds(command.Seconds!.Value))
            Finish();
    }

    protected override double Read(Signal signal) => Current is { } command ? command.Power ?? 100 : 0;
}
