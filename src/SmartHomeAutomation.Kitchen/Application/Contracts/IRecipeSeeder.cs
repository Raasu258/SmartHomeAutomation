namespace SmartHomeAutomation.Kitchen.Application.Contracts;

public interface IRecipeSeeder
{
    // productIds: key aus products.json → Product.Id, so wie IProductSeeder.SeedAsync sie liefert.
    // Rückgabe: Anzahl der neu angelegten Rezepte (schon vorhandene werden übersprungen).
    Task<int> SeedAsync(IReadOnlyDictionary<string, Guid> productIds, CancellationToken ct = default);
}
