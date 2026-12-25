using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Kitchen.Data;

namespace SmartHomeAutomation.Kitchen.Application.Services;

// Kitchens Antwort auf Inventorys Frage: Steckt das Produkt noch in einem Rezept oder in der 3D-Küche?
// Solange ja, löscht Inventory es nicht endgültig, sonst zeigte die Zutat auf ein Produkt, das es nicht mehr gibt.
internal sealed class KitchenProductUsageCheck(KitchenDbContext db) : IProductUsageCheck
{
    // Nutzt jeweils den Index auf ProductId.
    public async Task<bool> IsInUseAsync(Guid productId, CancellationToken ct = default) =>
        await db.Ingredients.AnyAsync(i => i.ProductId == productId, ct)
        || await db.Stations.AnyAsync(s => s.ProductId == productId, ct)
        || await db.Vessels.AnyAsync(v => v.Contents.Contains(productId), ct)
        || await db.StoredItems.AnyAsync(i => i.ProductId == productId, ct);
}
