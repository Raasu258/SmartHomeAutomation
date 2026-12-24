namespace SmartHomeAutomation.Kitchen.Contracts.Recipes;

public sealed record CookingStepDto(
    Guid Id,
    int Order,
    string Name,
    string? Description,
    TimeSpan Duration,
    IReadOnlyList<StepIngredientDto> UsedIngredients,
    CookingStepKind Kind,
    int? TargetTemperature);
