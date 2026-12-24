using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Was alle Geräte gemeinsam haben: einen Befehl nach dem anderen annehmen, Störungen, genau ein Ergebnis pro Befehl.
// Ein echtes Gerät (ESP32) braucht genau dieselbe Logik.
//
// Neues Gerät = Unterklasse mit CanDo, Start und Work, dazu eine Zeile in SimulatedKitchen.Create.
internal abstract class VirtualStation(LayoutStation layout, SimulatedKitchen kitchen)
{
    private Guid? _lastCommandId;
    private string? _error;

    public LayoutStation Layout { get; set; } = layout;
    public bool IsWorking => Current is not null;

    protected SimulatedKitchen Kitchen => kitchen;
    protected StationCommand? Current { get; private set; }

    public void Receive(StationCommand command)
    {
        switch (command.Action)
        {
            case StationAction.Stop:
                Fail(Mark("Gestoppt."));
                return;
            case StationAction.Break:
                BreakDown(Mark("Gerät reagiert nicht (simulierte Störung)."));
                return;
            case StationAction.CutWater or StationAction.Leak:
                Disturb(command.Action);
                return;
            case StationAction.Reset:
                _error = null;
                Repair();
                return;
            case StationAction.Refill:
                Refill();
                return;
        }

        // Der Broker darf eine Nachricht doppelt zustellen. Zweimal dosieren wäre schlimm.
        if (command.Id == _lastCommandId)
            return;
        _lastCommandId = command.Id;

        if (RefuseReason(command) is { } reason)
        {
            // Nichts passiert, also auch nichts dosiert: Dosed = 0 heißt "darf wiederholt werden".
            kitchen.Report(Layout.Id, new StationResult(command.Id, false, reason, Dosed: 0));
            return;
        }
        Current = command;
        Start(command);
    }

    public void Advance(TimeSpan time)
    {
        if (Current is { } command)
            Work(command, time);
        else
            Idle(time);
    }

    public virtual StationState GetState() => new(CommandId: Current?.Id, Error: _error);

    protected abstract bool CanDo(StationCommand command);
    protected virtual string? Missing(StationCommand command) => null;   // kann es, aber gerade fehlt etwas
    protected virtual void Start(StationCommand command) { }
    protected abstract void Work(StationCommand command, TimeSpan time);   // ruft am Ende Finish oder Fail auf
    protected virtual void Idle(TimeSpan time) { }                         // gerade kein Befehl
    protected virtual void Disturb(StationAction fault) { }                // Störung, die nur dieses Gerät kennt
    protected virtual void Repair() { }
    protected virtual void Refill() { }
    protected virtual decimal? DosedSoFar => null;
    protected virtual bool NeedsPot => true;

    protected void Finish() => End(succeeded: true, error: null);

    // Ohne laufenden Befehl passiert nichts.
    protected void Fail(string reason) => End(succeeded: false, reason);

    // Störung: Der Befehl endet, und bis zum Reset nimmt die Station keinen neuen an.
    protected void BreakDown(string reason)
    {
        _error = reason;
        Fail(reason);
    }

    private void End(bool succeeded, string? error)
    {
        if (Current is not { } command)
            return;
        Current = null;
        kitchen.Report(Layout.Id, new StationResult(command.Id, succeeded, error, DosedSoFar));
    }

    // Mark = wird übersetzt, aber erst in der Api. Deshalb feste Sätze ohne Namen darin.
    private string? RefuseReason(StationCommand command)
    {
        if (_error is not null)
            return _error;
        if (Current is not null)
            return Mark("Die Station arbeitet noch.");
        if (!CanDo(command))
            return Mark("Diesen Befehl kennt die Station nicht.");
        if (Missing(command) is { } missing)
            return missing;
        if (NeedsPot && kitchen.KnowsPotPosition && kitchen.PotAt != Layout.Id)
            return Mark("Hier steht kein Topf.");
        return null;
    }
}
