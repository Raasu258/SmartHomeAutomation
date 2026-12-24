namespace SmartHomeAutomation.Kitchen.Contracts.Runs;

// Ein Job, der gerade auf den Stationen gekocht wird (oder der letzte, der es wurde).
// CurrentStep: Index in Steps. Am Ende gleich Steps.Count.
// Message: was gerade zu tun ist oder schiefging. CanRetry: false, wenn niemand weiß, wie viel schon im Topf ist.
public sealed record RunDto(
    Guid JobId, string JobName, DateTime StartedAt, RunStatus Status,
    int CurrentStep, IReadOnlyList<RunStepDto> Steps, string? Message, bool CanRetry);

// StationId null = macht ein Mensch oder ist reine Wartezeit.
public sealed record RunStepDto(string RecipeName, string Text, Guid? StationId);
