using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Kitchen.Application.Contracts;

namespace SmartHomeAutomation.Api.Infrastructure;

internal static class SampleRecipes
{
    // Beim Start: Kocht die Küche inzwischen anders, sollen das auch die Beispiele, die schon in der Datenbank liegen. Was jemand
    // geändert hat, bleibt. Wer nie Beispiele eingespielt hat, bekommt hier auch keine.
    public static async Task UpdateSampleRecipesAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeSeeder>();
        if (await recipes.HasSamplesAsync(ct))
            await recipes.SeedAsync(await scope.ServiceProvider.GetRequiredService<IProductSeeder>().SeedAsync(ct), createMissing: false, ct);
    }
}
