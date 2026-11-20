using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Kitchen.Data;

namespace SmartHomeAutomation.Kitchen.Application.Services;

// Kitchens Antwort auf Inventorys Frage: Steckt das Produkt noch in einem Rezept?
// Solange ja, löscht Inventory es nicht endgültig, sonst zeigte die Zutat auf ein Produkt, das es nicht mehr gibt.
internal sealed class RecipeProductUsageCheck(KitchenDbContext db) : IProductUsageCheck
{
    public Task<bool> IsInUseAsync(Guid productId, CancellationToken ct = default) =>
        db.Ingredients.AnyAsync(i => i.ProductId == productId, ct);   // nutzt den Index auf ProductId
}
