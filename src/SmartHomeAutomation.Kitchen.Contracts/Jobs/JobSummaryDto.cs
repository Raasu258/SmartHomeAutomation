namespace SmartHomeAutomation.Kitchen.Contracts.Jobs;

public sealed record JobSummaryDto(Guid Id, string Name, DateTime DueDate, int RecipeCount, JobStatus Status);
