namespace SmartHomeAutomation.Kitchen.Contracts.Runs;

public sealed record StartRunRequest(Guid JobId);

// Step: der Schritt, den der Nutzer vor sich sieht. Ist die Küche inzwischen weiter (Doppelklick, zweites Handy),
// lehnt der Server ab, statt aus Versehen den nächsten Schritt zu bestätigen.
public sealed record RunDecisionRequest(int Step, RunDecision Decision);

public enum RunDecision
{
    Done,    // von Hand erledigt: weiter zum nächsten Schritt (auch nach einer Störung)
    Retry    // nach einer Störung: denselben Schritt noch einmal
}

public sealed record ChangeSpeedRequest(int Speed);
