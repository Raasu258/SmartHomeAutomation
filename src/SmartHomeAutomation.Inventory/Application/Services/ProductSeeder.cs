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
            var product = await db.Products.FirstOrDefaultAsync(p => p.Name == entry.Name, ct) ?? Add(entry);
            AddMissingTranslations(product, entry);

            if (!productIds.TryAdd(entry.Key, product.Id))
                throw new InvalidOperationException($"products.json: key '{entry.Key}' kommt doppelt vor.");
        }

        await db.SaveChangesAsync(ct);
        return productIds;
    }

    // Auch bei Produkten aus einem früheren Lauf, als es noch keine Übersetzungen gab.
    // Was der Nutzer eingetragen hat, bleibt: seine eigenen Produkte und schon vorhandene Übersetzungen.
    private static void AddMissingTranslations(Product product, ProductSeedEntry entry)
    {
        if (product.Origin != ProductOrigin.Seed)
            return;

        foreach (var (language, name) in entry.Translations ?? new Dictionary<string, string>())
            if (product.Translations.All(t => t.Language != language))
                product.Translate(language, name);
    }

    private Product Add(ProductSeedEntry entry)
    {
        Product product = entry.Food is { } food
            ? new FoodProduct(entry.Name, entry.DefaultUnit, ProductOrigin.Seed, food.Category, food.Diet, food.Allergens, food.Dosing)
            : new Product(entry.Name, entry.DefaultUnit, ProductOrigin.Seed);

        product.ChangeStockRules(minimumStock: null, entry.IsAlwaysAvailable);

        db.Products.Add(product);
        return product;   // Die Id vergibt der Konstruktor, sie steht also schon vor SaveChanges fest.
    }
}
