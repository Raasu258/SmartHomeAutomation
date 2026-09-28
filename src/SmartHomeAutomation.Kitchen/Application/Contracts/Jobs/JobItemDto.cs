namespace SmartHomeAutomation.Kitchen.Application.Contracts.Jobs;

public sealed record JobItemDto(Guid RecipeId, string RecipeName, int Servings, TimeSpan CookingTime);
