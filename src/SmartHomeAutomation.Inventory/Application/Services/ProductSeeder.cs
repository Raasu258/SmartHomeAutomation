using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Data;
using SmartHomeAutomation.Inventory.Data.Seed;
using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Application.Services;

// Spielt products.json in die DB ein und liefert key → Product.Id zurück.
// Die Map ist das Einzige, was Kitchen davon zu sehen bekommt: keine Entities, keine DTOs.
internal sealed class ProductSeeder(InventoryDbContext db) : IProductSeeder
{
    private const string ResourceName = "SmartHomeAutomation.Inventory.Data.Seed.products.json";

    public async Task<IReadOnlyDictionary<string, Guid>> SeedAsync(CancellationToken ct = default)
    {
        var entries = await EmbeddedJson.ReadAsync<List<ProductSeedEntry>>(typeof(ProductSeeder).Assembly, ResourceName, ct);

        var productIds = new Dictionary<string, Guid>();
        foreach (var entry in entries)
        {
            // Idempotent: Gibt es den Namen schon (egal ob aus einem früheren Seed oder vom Nutzer angelegt),
            // wird das vorhandene Produkt verwendet. Der Unique-Index auf Name würde ein zweites ohnehin ablehnen.
            // "==" vergleicht in SQL mit der case-insensitive Collation, "milch" findet also "Milch".
            var existingId = await db.Products
                .Where(p => p.Name == entry.Name)
                .Select(p => (Guid?)p.Id)
                .FirstOrDefaultAsync(ct);

            var id = existingId ?? Add(entry);

            if (!productIds.TryAdd(entry.Key, id))
                throw new InvalidOperationException($"products.json: key '{entry.Key}' kommt doppelt vor.");
        }

        await db.SaveChangesAsync(ct);
        return productIds;
    }

    private Guid Add(ProductSeedEntry entry)
    {
        Product product = entry.Food is { } food
            ? new FoodProduct(entry.Name, entry.DefaultUnit, ProductOrigin.Seed, food.Category, food.Diet, food.Allergens, food.Dosing)
            : new Product(entry.Name, entry.DefaultUnit, ProductOrigin.Seed);

        product.ChangeStockRules(minimumStock: null, entry.IsAlwaysAvailable);

        db.Products.Add(product);
        return product.Id;   // Die Id vergibt der Konstruktor, sie steht also schon vor SaveChanges fest.
    }
}
