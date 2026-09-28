namespace SmartHomeAutomation.Kitchen.Application.Contracts.Recipes;

public sealed record CookingStepDto(
    Guid Id,
    int Order,
    string Name,
    string? Description,
    TimeSpan Duration,
    IReadOnlyList<StepIngredientDto> UsedIngredients);
