namespace SmartHomeAutomation.Kitchen.Application.Contracts.Recipes;

public sealed record RecipeSummaryDto(Guid Id, string Name, TimeSpan CookingTime);
