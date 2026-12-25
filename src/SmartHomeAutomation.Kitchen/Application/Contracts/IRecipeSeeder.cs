using SmartHomeAutomation.Kitchen.Contracts.Runs;

namespace SmartHomeAutomation.Kitchen.Application.Contracts;

public interface IRecipeSeeder
{
    // productIds: key aus products.json → Product.Id, so wie IProductSeeder.SeedAsync sie liefert.
    // Rückgabe: Anzahl der neu angelegten Rezepte (schon vorhandene werden übersprungen).
    Task<int> SeedAsync(IReadOnlyDictionary<string, Guid> productIds, CancellationToken ct = default);

    // Die Beispielrezepte, die eine Küche kochen kann, nach Namen sortiert. Unabhängig davon, ob sie eingespielt sind.
    Task<IReadOnlyList<DemoSampleDto>> GetSamplesAsync(CancellationToken ct = default);
}
