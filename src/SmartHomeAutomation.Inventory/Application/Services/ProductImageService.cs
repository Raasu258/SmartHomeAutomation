using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Application.Mappings;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Inventory.Data;
using SmartHomeAutomation.SharedKernel.Images;

namespace SmartHomeAutomation.Inventory.Application.Services;

internal sealed class ProductImageService(InventoryDbContext db) : IProductImageService
{
    public async Task<ProductDto?> SetImageAsync(Guid productId, ProcessedImage image, CancellationToken ct = default)
    {
        var stored = new StoredImage(image);
        db.Images.Add(stored);
        return await ReplaceImageAsync(productId, stored.Id, ct);
    }

    public Task<ProductDto?> RemoveImageAsync(Guid productId, CancellationToken ct = default) =>
        ReplaceImageAsync(productId, newImageId: null, ct);

    // Projektion: Lädt nur die eine benötigte bytea-Spalte, nicht beide Größen.
    public Task<ImageContent?> GetImageAsync(Guid imageId, ImageVariant variant, CancellationToken ct = default)
    {
        var images = db.Images.AsNoTracking().Where(i => i.Id == imageId);
        return variant == ImageVariant.Full
            ? images.Select(i => new ImageContent(i.Data, i.ContentType)).FirstOrDefaultAsync(ct)
            : images.Select(i => new ImageContent(i.Thumbnail, i.ContentType)).FirstOrDefaultAsync(ct);
    }

    // Erst das Produkt umhängen, dann das alte Bild löschen. Beides in einer Transaktion:
    // Geht etwas schief, hat das Produkt weiter sein altes Bild, und es bleibt kein verwaistes Bild zurück.
    private async Task<ProductDto?> ReplaceImageAsync(Guid productId, Guid? newImageId, CancellationToken ct)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == productId, ct);
        if (product is null)
            return null;

        var oldImageId = product.ImageId;
        product.ChangeImage(newImageId);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.SaveChangesAsync(ct);
        if (oldImageId is { } oldId)
            await db.Images.Where(i => i.Id == oldId).ExecuteDeleteAsync(ct);   // ohne die Bytes vorher zu laden
        await transaction.CommitAsync(ct);

        return product.ToDto();
    }
}
