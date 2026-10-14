using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.SharedKernel.Images;

namespace SmartHomeAutomation.Inventory.Application.Contracts;

// Eigener Service statt IProductCatalog: Andere Module (Kitchen) brauchen den Katalog, aber keine Bild-Uploads.
public interface IProductImageService
{
    // null = Produkt nicht gefunden.
    Task<ProductDto?> SetImageAsync(Guid productId, ProcessedImage image, CancellationToken ct = default);
    Task<ProductDto?> RemoveImageAsync(Guid productId, CancellationToken ct = default);

    Task<ImageContent?> GetImageAsync(Guid imageId, ImageVariant variant, CancellationToken ct = default);
}
