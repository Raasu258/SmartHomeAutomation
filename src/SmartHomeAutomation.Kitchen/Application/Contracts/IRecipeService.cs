namespace SmartHomeAutomation.Kitchen.Application.Contracts;

public interface IRecipeService
{
    public sealed record CreateIngredientRequest(string Name, decimal Quantity, string Unit);
    public sealed record CreateRecipeRequest(string Name, IReadOnlyList<CreateIngredientRequest> Ingredients);
    public sealed record IngredientDto(Guid Id, string Name, decimal Quantity, string Unit);
    public sealed record RecipeDto(Guid Id, string Name, IReadOnlyList<IngredientDto> Ingredients);
    public sealed record RecipeSummaryDto(Guid Id, string Name, int IngredientCount);
}