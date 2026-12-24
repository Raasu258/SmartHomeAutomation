using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Fährt den Topf auf geradem Weg zur Zielstation. Meldet unterwegs, wo er ist.
internal sealed class VirtualTransporter(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    private const double MetersPerSecond = 0.2;   // langsam, damit nichts überschwappt

    private (double X, double Z) _pot = (layout.X, layout.Z);
    private bool _hasPot;

    protected override bool NeedsPot => false;

    public override StationState GetState() =>
        _hasPot ? base.GetState() with { PotX = Math.Round(_pot.X, 3), PotZ = Math.Round(_pot.Z, 3) } : base.GetState();

    protected override bool CanDo(StationCommand command) =>
        command.Action == StationAction.TakePot
        || command is { Action: StationAction.MovePot, TargetStationId: { } target } && _hasPot && Kitchen.FindInLayout(target) is not null;

    protected override void Start(StationCommand command)
    {
        Kitchen.PotAt = null;
        if (command.Action != StationAction.TakePot)
            return;

        // Der neue Topf steht dort bereit, wo der letzte abgestellt wurde.
        Kitchen.TakeNewPot();
        _hasPot = true;
    }

    protected override void Work(StationCommand command, TimeSpan time)
    {
        if (command.Action == StationAction.TakePot)
        {
            Finish();
            return;
        }

        if (Kitchen.FindInLayout(command.TargetStationId!.Value) is not { } target)
        {
            Fail(Mark("Die Zielstation gibt es nicht mehr."));
            return;
        }

        var (dx, dz) = (target.X - _pot.X, target.Z - _pot.Z);
        var distance = Math.Sqrt(dx * dx + dz * dz);
        var reach = MetersPerSecond * time.TotalSeconds;
        if (distance > reach)
        {
            _pot = (_pot.X + dx / distance * reach, _pot.Z + dz / distance * reach);
            return;
        }
        _pot = (target.X, target.Z);
        Kitchen.PotAt = target.Id;
        Finish();
    }
}
