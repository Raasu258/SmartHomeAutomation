namespace SmartHomeAutomation.Kitchen.Contracts.Recipes;

public sealed record RecipeSummaryDto(Guid Id, string Name, int Servings, TimeSpan CookingTime, Guid? ImageId);
