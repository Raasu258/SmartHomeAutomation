using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.SharedKernel.Images;

namespace SmartHomeAutomation.Kitchen.Application.Contracts;

public interface IRecipeImageService
{
    // null = Rezept nicht gefunden.
    Task<RecipeDto?> SetImageAsync(Guid recipeId, ProcessedImage image, CancellationToken ct = default);
    Task<RecipeDto?> RemoveImageAsync(Guid recipeId, CancellationToken ct = default);

    Task<ImageContent?> GetImageAsync(Guid imageId, ImageVariant variant, CancellationToken ct = default);
}
