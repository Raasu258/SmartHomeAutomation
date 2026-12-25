using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Data;
using SmartHomeAutomation.SharedKernel.Images;

namespace SmartHomeAutomation.Kitchen.Application.Services;

// Gleiches Vorgehen wie ProductImageService im Inventory. Das Ergebnis ist das komplette Rezept,
// dafür sorgt der RecipeService (Zutaten, Produkte aus dem Katalog), statt das hier nachzubauen.
internal sealed class RecipeImageService(KitchenDbContext db, IRecipeService recipes) : IRecipeImageService
{
    public async Task<RecipeDto?> SetImageAsync(Guid recipeId, ProcessedImage image, CancellationToken ct = default)
    {
        var stored = new StoredImage(image);
        db.Images.Add(stored);
        return await ReplaceImageAsync(recipeId, stored.Id, ct);
    }

    public Task<RecipeDto?> RemoveImageAsync(Guid recipeId, CancellationToken ct = default) =>
        ReplaceImageAsync(recipeId, newImageId: null, ct);

    // Projektion: Lädt nur die eine benötigte bytea-Spalte, nicht beide Größen.
    public Task<ImageContent?> GetImageAsync(Guid imageId, ImageVariant variant, CancellationToken ct = default)
    {
        var images = db.Images.AsNoTracking().Where(i => i.Id == imageId);
        return variant == ImageVariant.Full
            ? images.Select(i => new ImageContent(i.Data, i.ContentType)).FirstOrDefaultAsync(ct)
            : images.Select(i => new ImageContent(i.Thumbnail, i.ContentType)).FirstOrDefaultAsync(ct);
    }

    // Erst das Rezept umhängen, dann das alte Bild löschen. Beides in einer Transaktion:
    // Geht etwas schief, hat das Rezept weiter sein altes Bild, und es bleibt kein verwaistes Bild zurück.
    private async Task<RecipeDto?> ReplaceImageAsync(Guid recipeId, Guid? newImageId, CancellationToken ct)
    {
        // Ohne Zutaten und Schritte: Hier ändert sich nur die Bild-Id.
        var recipe = await db.Recipes.FirstOrDefaultAsync(r => r.Id == recipeId, ct);
        if (recipe is null)
            return null;

        var oldImageId = recipe.ImageId;
        recipe.ChangeImage(newImageId);

        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            await db.SaveChangesAsync(ct);
            if (oldImageId is { } oldId)
                await db.Images.Where(i => i.Id == oldId).ExecuteDeleteAsync(ct);   // ohne die Bytes vorher zu laden
            await transaction.CommitAsync(ct);
        }

        return await recipes.GetByIdAsync(recipeId, ct: ct);
    }
}
