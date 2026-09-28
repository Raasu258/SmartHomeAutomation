namespace SmartHomeAutomation.Kitchen.Application.Contracts.Jobs;

// DateTimeOffset, damit der Client die Zeitzone mitschickt ("2026-10-01T18:00:00+02:00").
// Gespeichert wird in UTC.
public sealed record CreateJobRequest(
    string Name,
    string? Description,
    DateTimeOffset DueDate,
    IReadOnlyList<JobItemInput> Items);
