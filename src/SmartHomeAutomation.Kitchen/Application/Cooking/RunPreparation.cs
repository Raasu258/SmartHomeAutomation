using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Application.Services;
using SmartHomeAutomation.Kitchen.Contracts.Runs;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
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
        return job is null ? null : await PlanAsync(job, ct);
    }

    // job: mit allen Rezepten geladen.
    private async Task<Plan> PlanAsync(Job job, CancellationToken ct)
    {
        // Veraltet heißt: Mengen oder Zeiten passen vielleicht nicht mehr. Dann lieber gar nicht erst planen.
        var outdated = job.Items.Select(i => i.Recipe)
            .Where(r => r.MachineRecipe?.IsOutdated(r) == true)
            .Select(r => T($"'{r.DisplayName}' wurde geändert. Erst das Maschinenrezept prüfen und speichern."))
            .ToList();
        if (outdated.Count > 0)
            return new Plan(job.Name, [], outdated);

        var stations = await LoadStationsAsync(ct);
        var products = await catalog.GetByIdsAsync(job.Items.SelectMany(i => i.Recipe.Ingredients).Select(i => i.ProductId)
            .Concat(stations.SelectMany(s => s.Contents).Where(i => i.IsOut).Select(i => i.ProductId)), ct);

        var steps = KitchenPlanner.Plan(job, stations, products, DateTime.UtcNow);
        var problems = FindProblems(steps, stations, products);
        var used = steps.OfType<UseStation>().Select(s => s.StationId).ToHashSet();
        return new Plan(job.Name, steps, problems, stations.FirstOrDefault(s => used.Contains(s.Id) && !s.IsSimulated)?.Name);
    }

    public async Task<KitchenRun?> PrepareAsync(Guid jobId, bool isTest, CancellationToken ct)
    {
        if (await PlanAsync(jobId, ct) is not { } plan)
            return null;
        return ToRun(jobId, plan, isTest);
    }

    // Ohne Job, nur zum Zuschauen. Zwei Beispiele, die zusammen fast alles zeigen: Schränke, Aufzug, beide Herde, Würzen, Rühren.
    // sampleProducts: key → Product.Id, nur für die Beispiele nötig. null = Rezept unbekannt.
    public async Task<KitchenRun?> PrepareDemoAsync(StartDemoRequest request, IReadOnlyDictionary<string, Guid> sampleProducts, CancellationToken ct)
    {
        if (!await db.Stations.AnyAsync(s => s.Kind == StationKind.Hob, ct))
            throw new ConflictException(T("Für die Demo braucht die Küche einen Herd. Unter „Bauen“ die Standardküche aufstellen."));

        var recipes = request.RecipeId is { } id
            ? await db.Recipes.AsNoTracking().WithDetails().Where(r => r.Id == id).ToListAsync(ct)
            : await RecipeSeeder.BuildAsync(request.Sample is { } sample ? [sample] : ["Grießbrei", "Couscous mit Erbsen"], sampleProducts, ct);
        if (recipes.Count == 0)
            return null;
        var name = recipes.Count > 1 ? "Demo" : recipes[0].DisplayName;
        return ToRun(jobId: null, await PlanAsync(Job.ForPlanning(name, recipes.Select(r => (r, r.Servings))), ct), isTest: true);
    }

    private static KitchenRun ToRun(Guid? jobId, Plan plan, bool isTest)
    {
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
        var products = await catalog.GetByIdsAsync(stations.SelectMany(s => s.Contents).Where(i => i.IsOut).Select(i => i.ProductId), ct);
        var steps = KitchenPlanner.PlanCleaning(stations, products, DateTime.UtcNow);
        if (steps.Count == 0)
            throw new ConflictException(T("Es ist schon alles sauber und an seinem Platz."));
        var problems = FindProblems(steps, stations, products);
        return problems.Count == 0 ? new KitchenRun(jobId: null, jobName: "", steps) : throw new ConflictException(string.Join(" ", problems));
    }

    // Sortiert, damit derselbe Job immer gleich geplant wird.
    private async Task<IReadOnlyList<Station>> LoadStationsAsync(CancellationToken ct) =>
        await db.Stations.AsNoTracking().WithParts().OrderBy(s => s.Name).ThenBy(s => s.Id).ToListAsync(ct);

    private IReadOnlyList<string> FindProblems(
        IReadOnlyList<PlannedStep> steps, IReadOnlyList<Station> stations, IReadOnlyDictionary<Guid, ProductDto> products) =>
        !gateway.IsConnected && steps.OfType<UseStation>().Any()
            ? [T("Keine Verbindung zu den Stationen (MQTT-Broker). Siehe src/docu/simulated-kitchen.md.")]
            : KitchenPlanner.FindProblems(steps, stations, products, gateway.GetState);
}
