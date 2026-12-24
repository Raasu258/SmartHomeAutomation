using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Data;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Lädt alles, was der KitchenPlanner braucht, und prüft, ob es losgehen kann. Getrennt vom KitchenRunner, weil der die
// ganze Zeit lebt, ein DbContext aber nur für einen Vorgang.
internal sealed class RunPreparation(KitchenDbContext db, IProductCatalog catalog, IStationGateway gateway)
{
    // null = Job unbekannt.
    public async Task<KitchenRun?> PrepareAsync(Guid jobId, CancellationToken ct)
    {
        var job = await db.Jobs.AsNoTracking()
            .Include(j => j.Items).ThenInclude(i => i.Recipe).ThenInclude(r => r.Ingredients)
            .Include(j => j.Items).ThenInclude(i => i.Recipe).ThenInclude(r => r.CookingSteps).ThenInclude(s => s.UsedIngredients)
            .AsSplitQuery()
            .FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job is null)
            return null;

        // Gibt es zwei Herde, nimmt der Planer den ersten. Sortiert, damit es immer derselbe ist.
        var stations = await db.Stations.AsNoTracking().OrderBy(s => s.Name).ThenBy(s => s.Id).ToListAsync(ct);
        var products = await catalog.GetByIdsAsync(job.Items.SelectMany(i => i.Recipe.Ingredients).Select(i => i.ProductId), ct);

        var plan = KitchenPlanner.Plan(job, stations, products);
        if (!gateway.IsConnected && plan.OfType<UseStation>().Any())
            throw new ConflictException("Keine Verbindung zu den Stationen (MQTT-Broker). Siehe src/docu/simulated-kitchen.md.");

        var problems = KitchenPlanner.FindProblems(plan, stations, gateway.GetState);
        if (problems.Count > 0)
            throw new ConflictException(string.Join(" ", problems));

        return new KitchenRun(job.Id, job.Name, plan);
    }
}
