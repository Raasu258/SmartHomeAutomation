using SmartHomeAutomation.Kitchen.Contracts.Runs;

namespace SmartHomeAutomation.Kitchen.Application.Contracts;

public interface IRecipeSeeder
{
    // productIds: key aus products.json → Product.Id, so wie IProductSeeder.SeedAsync sie liefert.
    // Vorhandene bekommen den neuesten Stand, solange sie niemand geändert hat (Recipe.IsSample). createMissing = false: nur das.
    // Rückgabe: Anzahl der neu angelegten Rezepte.
    Task<int> SeedAsync(IReadOnlyDictionary<string, Guid> productIds, bool createMissing = true, CancellationToken ct = default);

    // Gibt es Rezepte, die SeedAsync auf den neuesten Stand bringen dürfte?
    Task<bool> HasSamplesAsync(CancellationToken ct = default);

    // Die Beispielrezepte, die eine Küche kochen kann, nach Namen sortiert. Unabhängig davon, ob sie eingespielt sind.
    Task<IReadOnlyList<DemoSampleDto>> GetSamplesAsync(CancellationToken ct = default);
}
