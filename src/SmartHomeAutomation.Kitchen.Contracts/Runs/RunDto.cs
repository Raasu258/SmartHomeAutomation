namespace SmartHomeAutomation.Kitchen.Contracts.Runs;

// Ein Job, der gerade auf den Stationen gekocht wird (oder der letzte, der es wurde).
// JobId null: Demo (IsTest) oder es wird aufgeräumt (IsCleaning, dann ist JobName leer).
// Steps: Mit mehreren Töpfen können mehrere gleichzeitig laufen, siehe RunStepDto.State.
// Questions: worauf die Küche wartet. Mehrere, wenn an zwei Töpfen gleichzeitig etwas zu tun ist.
// Message: wie es ausgegangen ist. Null, solange gekocht wird.
public sealed record RunDto(
    Guid? JobId, string JobName, DateTime StartedAt, RunStatus Status,
    IReadOnlyList<RunStepDto> Steps, IReadOnlyList<RunQuestionDto> Questions, string? Message, bool IsTest)
{
    public bool IsCleaning => JobId is null && !IsTest;
}

// Ein Punkt der Checkliste. StationId: wer ihn ausführt. Null = ein Mensch (IsByHand), oder es vergeht nur Zeit.
// RecipeStep: Name des Rezeptschritts, zu dem er gehört. Null = gehört zu keinem ("Topf holen").
public sealed record RunStepDto(string RecipeName, string Text, Guid? StationId, string? RecipeStep, bool IsByHand, RunStepState State);

public enum RunStepState { Open, Active, Done }

// Step: Index in RunDto.Steps. IsFault: Eine Station hat ein Problem. Sonst ist etwas von Hand zu tun.
// CanRetry: false, wenn niemand weiß, wie viel schon im Topf ist.
public sealed record RunQuestionDto(int Step, bool IsFault, string Message, bool CanRetry);

// Die Checkliste eines Jobs, auch schon vor dem Start. Hat die Küche noch nicht damit angefangen, ist jeder Schritt offen.
// Problems: was einem Start im Weg steht.
public sealed record JobPlanDto(IReadOnlyList<RunStepDto> Steps, IReadOnlyList<string> Problems);
