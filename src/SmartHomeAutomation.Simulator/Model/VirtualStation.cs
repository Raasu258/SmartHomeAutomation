using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Was alle Geräte gemeinsam haben: einen Befehl nach dem anderen annehmen, Störungen, genau ein Ergebnis pro Befehl.
// Ein echtes Gerät (ESP32) braucht genau dieselbe Logik.
//
// Neues Gerät = Unterklasse mit CanDo, Start und Work, dazu eine Zeile in SimulatedKitchen.Create. Zum Testen einzelner Bauteile MovePart.
internal abstract class VirtualStation(LayoutStation layout, SimulatedKitchen kitchen)
{
    private Guid? _lastCommandId;
    private string? _error;
    private TimeSpan _tested;

    public LayoutStation Layout { get; set; } = layout;
    public bool IsWorking => Current is not null;
    public bool IsBroken => _error is not null;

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
            case StationAction.CutWater or StationAction.Leak or StationAction.Clog:
                Disturb(command.Action);
                return;
            case StationAction.Reset:
                _error = null;
                Repair();
                return;
            case StationAction.Refill:
                Refill();
                return;
            case StationAction.Clear when command.FromStationId is { } from:
                if ((kitchen.PotAt(from) ?? kitchen.CargoAt(from)) is { } taken)
                    kitchen.PutAway(taken);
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
        if (command.Action == StationAction.Test)
            StartTest();
        else
            Start(command);
    }

    public void Advance(TimeSpan time)
    {
        if (Current is { Action: StationAction.Test } test)
            Test(test.Part!.Value, TimeSpan.FromSeconds(test.Seconds!.Value), time);
        else if (Current is { } command)
            Work(command, time);
        else
            Idle(time);
    }

    // Strom weg oder Steuerung abgestürzt: Der Befehl ist einfach vergessen, niemand meldet noch ein Ergebnis.
    public void PowerOff()
    {
        Current = null;
        Idle(TimeSpan.Zero);
    }

    // Töpfe und Dose meldet das Gerät, bei dem sie gerade sind.
    public virtual StationState GetState()
    {
        var pots = kitchen.Pots.Where(p => p.HolderId == Layout.Id)
            .Select(p => new PotState(Round(p.Position.X), Round(p.Position.Y), Round(p.Position.Z), p.At, Math.Round(p.Tilt),
                Round(Pot.HeightOf(p.Grams)), Round(Pot.HeightOf(p.ClearWater)))).ToList();
        var box = kitchen.Boxes.FirstOrDefault(b => b.HolderId == Layout.Id);
        return new StationState(
            CommandId: Current?.Id, Error: _error,
            Pots: pots.Count == 0 ? null : pots,
            Box: box is null ? null : new BoxState(
                Round(box.Position.X), Round(box.Position.Y), Round(box.Position.Z), box.Grams > 0, box.IsTipping, Math.Round(box.Tilt), box.ProductId, box.Filling == Filling.Liquid),
            Signals: Layout.Pins?.Keys.ToDictionary(s => s, s => Math.Round(Read(s), 1)));

        static double Round(double meters) => Math.Round(meters, 3);
    }

    protected abstract bool CanDo(StationCommand command);
    protected virtual string? Missing(StationCommand command) => null;   // kann es, aber gerade fehlt etwas
    protected virtual void Start(StationCommand command) { }
    protected abstract void Work(StationCommand command, TimeSpan time);   // ruft am Ende Finish oder Fail auf
    protected virtual void StartTest() { }
    protected virtual bool MovePart(Signal part, bool isOut, TimeSpan time) => true;   // ein Stück aus der Ruhestellung heraus oder zurück. true = ist da
    protected virtual void Idle(TimeSpan time) { }                         // gerade kein Befehl
    protected virtual void Disturb(StationAction fault) { }                // Störung, die nur dieses Gerät kennt
    protected virtual void Repair() { }
    protected virtual void Refill() { }
    protected virtual double Read(Signal signal) => 0;                     // was jetzt auf der Leitung liegt, an/aus als 1/0
    protected virtual decimal? DosedSoFar => null;
    protected virtual bool NeedsPot => true;
    protected virtual Guid PotPlace(StationCommand command) => Layout.Id;  // wo der Topf dafür stehen muss

    private void Test(Signal part, TimeSpan duration, TimeSpan time)
    {
        if (_tested < duration)
            _tested += MovePart(part, isOut: true, time) ? time : TimeSpan.Zero;
        else if (MovePart(part, isOut: false, time))
            Finish();
    }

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
        Idle(TimeSpan.Zero);   // Motor und Heizung sofort aus, nicht erst beim nächsten Takt
        kitchen.Report(Layout.Id, new StationResult(command.Id, succeeded, error, DosedSoFar));
    }

    // Mark = wird übersetzt, aber erst in der Api. Deshalb feste Sätze ohne Namen darin.
    private string? RefuseReason(StationCommand command)
    {
        if (_error is not null)
            return _error;
        if (Current is not null)
            return Mark("Die Station arbeitet noch.");
        if (command.Action == StationAction.Test)
        {
            _tested = TimeSpan.Zero;
            return command is not { Part: { } part, Seconds: > 0 and <= StationTest.MaxSeconds } || !Wiring.TestablePartsOf(Layout.Kind).Contains(part)
                ? Mark("Diesen Befehl kennt die Station nicht.")
                : kitchen.CargoAt(Layout.Id) is null ? null : Mark("Hier steht noch etwas. Zuerst aufräumen.");
        }
        if (!CanDo(command))
            return Mark("Diesen Befehl kennt die Station nicht.");
        if (Missing(command) is { } missing)
            return missing;
        if (NeedsPot && kitchen.PotAt(PotPlace(command)) is null)
            return Mark("Hier steht kein Topf.");
        return null;
    }
}
