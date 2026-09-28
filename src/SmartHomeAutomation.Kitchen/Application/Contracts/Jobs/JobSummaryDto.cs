namespace SmartHomeAutomation.Kitchen.Application.Contracts.Jobs;

public sealed record JobSummaryDto(Guid Id, string Name, DateTime DueDate, int RecipeCount);
