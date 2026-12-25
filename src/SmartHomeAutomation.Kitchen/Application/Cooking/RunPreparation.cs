using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Data;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Lädt alles, was der KitchenPlanner braucht, und prüft, ob es losgehen kann. Getrennt vom KitchenRunner, weil der die
// ganze Zeit lebt, ein DbContext aber nur für einen Vorgang.
internal sealed class RunPreparation(KitchenDbContext db, IProductCatalog catalog, IStationGateway gateway)
{
    internal sealed record Plan(string JobName, IReadOnlyList<PlannedStep> Steps, IReadOnlyList<string> Problems, string? RealDevice = null);

    // null = Job unbekannt.
    public async Task<Plan?> PlanAsync(Guid jobId, CancellationToken ct)
    {
        var job = await db.Jobs.AsNoTracking()
            .Include(j => j.Items).ThenInclude(i => i.Recipe).ThenInclude(r => r.Ingredients)
            .Include(j => j.Items).ThenInclude(i => i.Recipe).ThenInclude(r => r.CookingSteps).ThenInclude(s => s.UsedIngredients)
            .Include(j => j.Items).ThenInclude(i => i.Recipe).ThenInclude(r => r.MachineRecipe).ThenInclude(m => m!.Steps)
            .AsSplitQuery()
            .FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job is null)
            return null;

        // Veraltet heißt: Mengen oder Zeiten passen vielleicht nicht mehr. Dann lieber gar nicht erst planen.
        var outdated = job.Items.Select(i => i.Recipe)
            .Where(r => r.MachineRecipe?.IsOutdated(r) == true)
            .Select(r => T($"'{r.DisplayName}' wurde geändert. Erst das Maschinenrezept prüfen und speichern."))
            .ToList();
        if (outdated.Count > 0)
            return new Plan(job.Name, [], outdated);

        var stations = await LoadStationsAsync(ct);
        var products = await catalog.GetByIdsAsync(job.Items.SelectMany(i => i.Recipe.Ingredients).Select(i => i.ProductId), ct);

        var steps = KitchenPlanner.Plan(job, stations, products, DateTime.UtcNow);
        var problems = FindProblems(steps, stations, products);
        var used = steps.OfType<UseStation>().Select(s => s.StationId).ToHashSet();
        return new Plan(job.Name, steps, problems, stations.FirstOrDefault(s => used.Contains(s.Id) && !s.IsSimulated)?.Name);
    }

    public async Task<KitchenRun?> PrepareAsync(Guid jobId, bool isTest, CancellationToken ct)
    {
        if (await PlanAsync(jobId, ct) is not { } plan)
            return null;
        if (plan.Problems.Count > 0)
            throw new ConflictException(string.Join(" ", plan.Problems));

        // Ein echter Herd würde wirklich heizen und echte Zutaten verbrauchen, die dann keiner abbucht.
        if (isTest && plan.RealDevice is { } device)
            throw new ConflictException(T($"Ein Probelauf geht nur mit simulierten Geräten, '{device}' ist echt."));
        return new KitchenRun(jobId, plan.JobName, plan.Steps, isTest);
    }

    public async Task<KitchenRun> PrepareCleaningAsync(CancellationToken ct)
    {
        var stations = await LoadStationsAsync(ct);
        var steps = KitchenPlanner.PlanCleaning(stations, DateTime.UtcNow);
        if (steps.Count == 0)
            throw new ConflictException(T("Es ist schon alles sauber und an seinem Platz."));
        var problems = FindProblems(steps, stations, new Dictionary<Guid, ProductDto>());
        return problems.Count == 0 ? new KitchenRun(jobId: null, jobName: "", steps) : throw new ConflictException(string.Join(" ", problems));
    }

    // Gibt es zwei Herde, nimmt der Planer den ersten. Sortiert, damit es immer derselbe ist.
    private async Task<IReadOnlyList<Station>> LoadStationsAsync(CancellationToken ct) =>
        await db.Stations.AsNoTracking().WithParts().OrderBy(s => s.Name).ThenBy(s => s.Id).ToListAsync(ct);

    private IReadOnlyList<string> FindProblems(
        IReadOnlyList<PlannedStep> steps, IReadOnlyList<Station> stations, IReadOnlyDictionary<Guid, ProductDto> products) =>
        !gateway.IsConnected && steps.OfType<UseStation>().Any()
            ? [T("Keine Verbindung zu den Stationen (MQTT-Broker). Siehe src/docu/simulated-kitchen.md.")]
            : KitchenPlanner.FindProblems(steps, stations, products, gateway.GetState);
}
