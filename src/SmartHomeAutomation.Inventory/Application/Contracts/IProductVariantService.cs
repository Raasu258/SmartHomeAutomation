using SmartHomeAutomation.Inventory.Contracts.Variants;

namespace SmartHomeAutomation.Inventory.Application.Contracts;

public interface IProductVariantService
{
    // Ohne productId alle Varianten (für den Kassenzettel-Dialog, der sie lokal nach Produkt filtert).
    Task<IReadOnlyList<ProductVariantDto>> GetAllAsync(Guid? productId = null, CancellationToken ct = default);
    Task<ProductVariantDto?> GetByIdAsync(Guid id, CancellationToken ct = default);

    // null = Produkt existiert nicht (→ 404).
    Task<ProductVariantDto?> CreateAsync(Guid productId, CreateProductVariantRequest request, CancellationToken ct = default);
    Task<ProductVariantDto?> UpdateAsync(Guid id, UpdateProductVariantRequest request, CancellationToken ct = default);

    // null = Variante existiert nicht. Unbekanntes Ziel-Produkt → ArgumentException (400).
    Task<ProductVariantDto?> MoveAsync(Guid id, MoveProductVariantRequest request, CancellationToken ct = default);

    // Barcodes und gelernte Bon-Texte der Variante gehen mit.
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}
