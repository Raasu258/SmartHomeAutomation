namespace SmartHomeAutomation.Kitchen.Contracts.Runs;

// IsTest: Probelauf. Der Job bleibt geplant, und der echte Bestand ändert sich nicht. Nur mit simulierten Geräten.
public sealed record StartRunRequest(Guid JobId, bool IsTest = false);

// Zum Zuschauen, ohne Job: kocht ein eigenes Rezept (RecipeId) oder ein Beispiel (Sample, siehe DemoSampleDto) in der simulierten
// Küche. Beides null = zwei Beispiele gleichzeitig.
public sealed record StartDemoRequest(Guid? RecipeId = null, string? Sample = null);

// Ein Beispielrezept, das die App mitbringt. Sample ist sein Schlüssel, Name der Name in der Sprache des Nutzers.
public sealed record DemoSampleDto(string Sample, string Name);

// Step: der Schritt, zu dem die Frage gehört (RunQuestionDto). Ist die Küche inzwischen weiter (Doppelklick, zweites Handy),
// lehnt der Server ab, statt aus Versehen den nächsten Schritt zu bestätigen.
public sealed record RunDecisionRequest(int Step, RunDecision Decision);

public enum RunDecision
{
    Done,    // von Hand erledigt: weiter zum nächsten Schritt (auch nach einer Störung)
    Retry    // nach einer Störung: denselben Schritt noch einmal
}

public sealed record ChangeSpeedRequest(int Speed);
