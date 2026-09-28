namespace SmartHomeAutomation.Kitchen.Application.Contracts.Jobs;

public sealed record UpdateJobRequest(
    string Name,
    string? Description,
    DateTimeOffset DueDate,
    IReadOnlyList<JobItemInput> Items);
