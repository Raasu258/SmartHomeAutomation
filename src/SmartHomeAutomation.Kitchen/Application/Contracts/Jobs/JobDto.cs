namespace SmartHomeAutomation.Kitchen.Application.Contracts.Jobs;

public sealed record JobDto(
    Guid Id,
    string Name,
    string? Description,
    DateTime DueDate,
    DateTime CreatedAt,
    TimeSpan EstimatedDuration,
    IReadOnlyList<JobItemDto> Items);
