namespace SmartHomeAutomation.Kitchen.Contracts.Runs;

// Ein Job, der gerade auf den Stationen gekocht wird (oder der letzte, der es wurde).
// JobId null: Es wird aufgeräumt (IKitchenRunner.StartCleaningAsync), dann ist JobName leer.
// CurrentStep: Index in Steps. Am Ende gleich Steps.Count.
// Message: was gerade zu tun ist oder schiefging. CanRetry: false, wenn niemand weiß, wie viel schon im Topf ist.
public sealed record RunDto(
    Guid? JobId, string JobName, DateTime StartedAt, RunStatus Status,
    int CurrentStep, IReadOnlyList<RunStepDto> Steps, string? Message, bool CanRetry, bool IsTest);

// Ein Punkt der Checkliste. StationId: wer ihn ausführt. Null = ein Mensch (IsByHand), oder es vergeht nur Zeit.
// RecipeStep: Name des Rezeptschritts, zu dem er gehört. Null = gehört zu keinem ("Topf holen").
public sealed record RunStepDto(string RecipeName, string Text, Guid? StationId, string? RecipeStep, bool IsByHand);

// Die Checkliste eines Jobs, auch schon vor dem Start.
// CurrentStep: Index in Steps, solange (und nachdem) die Küche daran gekocht hat. Null = von der Küche noch nicht angefangen.
// Problems: was einem Start im Weg steht.
public sealed record JobPlanDto(IReadOnlyList<RunStepDto> Steps, int? CurrentStep, IReadOnlyList<string> Problems);
