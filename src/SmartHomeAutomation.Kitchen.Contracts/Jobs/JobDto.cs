namespace SmartHomeAutomation.Kitchen.Contracts.Jobs;

public sealed record JobDto(
    Guid Id,
    string Name,
    string? Description,
    DateTime DueDate,
    DateTime CreatedAt,
    TimeSpan EstimatedDuration,
    JobStatus Status,
    IReadOnlyList<JobItemDto> Items);
