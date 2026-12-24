using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Jobs;
using SmartHomeAutomation.Kitchen.Application.Mappings;
using SmartHomeAutomation.Kitchen.Data;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Services;

internal sealed class JobService(KitchenDbContext db, IStockReservationService reservations, IKitchenRunner runner) : IJobService
{
    public async Task<JobDto> CreateAsync(CreateJobRequest request, CancellationToken ct = default)
    {
        await EnsureRecipesExistAsync(request.Items, ct);

        var job = new Job(request.Name, request.DueDate.UtcDateTime, request.Description);
        foreach (var item in request.Items)
            job.AddRecipe(item.RecipeId, item.Servings);

        db.Jobs.Add(job);
        await db.SaveChangesAsync(ct);

        // Neu laden, damit Rezeptnamen und Kochzeiten fürs DTO da sind.
        return await GetByIdAsync(job.Id, ct)
               ?? throw new InvalidOperationException($"Job {job.Id} wurde gespeichert, aber nicht gefunden.");
    }

    public async Task<JobDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var job = await LoadJob(tracking: false).FirstOrDefaultAsync(j => j.Id == id, ct);
        return job?.ToDto();
    }

    public async Task<IReadOnlyList<JobSummaryDto>> GetAllAsync(CancellationToken ct = default) =>
        await db.Jobs
            .AsNoTracking()
            .OrderBy(j => j.DueDate)
            .Select(j => new JobSummaryDto(j.Id, j.Name, j.DueDate, j.Items.Count, j.Status))
            .ToListAsync(ct);

    public async Task<JobDto?> UpdateAsync(Guid id, UpdateJobRequest request, CancellationToken ct = default)
    {
        var job = await db.Jobs.Include(j => j.Items).FirstOrDefaultAsync(j => j.Id == id, ct);
        if (job is null)
            return null;

        await EnsureRecipesExistAsync(request.Items, ct);

        job.Rename(request.Name);
        job.ChangeDescription(request.Description);
        job.Reschedule(request.DueDate.UtcDateTime);
        job.ReplaceItems(request.Items.Select(i => (i.RecipeId, i.Servings)));

        await db.SaveChangesAsync(ct);

        return await GetByIdAsync(id, ct);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var job = await db.Jobs.FirstOrDefaultAsync(j => j.Id == id, ct);
        if (job is null)
            return false;

        job.EnsureCanBeDeleted();
        await ReleaseLeftoversAsync(id, ct);

        db.Jobs.Remove(job);   // JobItems löscht Postgres per ON DELETE CASCADE.
        await db.SaveChangesAsync(ct);
        return true;
    }

    // Die vier Statuswechsel laufen gleich ab:
    //   1. Status in der Entity ändern. Ist der Wechsel verboten, fliegt hier die Exception, und nichts ist passiert.
    //   2. Bestand im Inventory ändern (eigene Transaktion). Geht das nicht, wird der Status nicht gespeichert.
    //   3. Status speichern.
    // Stürzt der Server zwischen 2 und 3 ab, steht der Job noch im alten Status. Der Nutzer drückt den Knopf noch einmal,
    // und das Inventory erkennt die Wiederholung (siehe IStockReservationService).
    public Task<JobDto?> StartAsync(Guid id, CancellationToken ct = default) =>
        ChangeStatusAsync(id, job => job.Start(), job => reservations.ReserveAsync(id, job.RequiredIngredients(), ct), ct);

    public Task<JobDto?> CompleteAsync(Guid id, CancellationToken ct = default) =>
        ChangeStatusAsync(id, job => { EnsureNotCooking(id); job.Complete(); }, _ => reservations.ConsumeAsync(id, ct), ct);

    public Task<JobDto?> FailAsync(Guid id, FailJobRequest request, CancellationToken ct = default) =>
        ChangeStatusAsync(id, job => { EnsureNotCooking(id); job.Fail(); }, _ => reservations.ReleaseAsync(id, request.Lost, ct), ct);

    public Task<JobDto?> CancelAsync(Guid id, CancellationToken ct = default) =>
        ChangeStatusAsync(id, job => job.Cancel(), _ => ReleaseLeftoversAsync(id, ct), ct);

    public async Task<IReadOnlyList<ProductAmount>?> GetReservedAsync(Guid id, CancellationToken ct = default) =>
        await db.Jobs.AnyAsync(j => j.Id == id, ct) ? await reservations.GetAsync(id, ct) : null;

    // Sonst würde der Herd weiterlaufen, obwohl der Job als beendet gilt.
    private void EnsureNotCooking(Guid id)
    {
        if (runner.IsCooking(id))
            throw new ConflictException(T("Die Küche kocht gerade daran. Erst in der Küchenansicht stoppen."));
    }

    private async Task<JobDto?> ChangeStatusAsync(Guid id, Action<Job> change, Func<Job, Task> updateStock, CancellationToken ct)
    {
        var job = await LoadJob(tracking: true).FirstOrDefaultAsync(j => j.Id == id, ct);
        if (job is null)
            return null;

        change(job);
        await updateStock(job);
        await db.SaveChangesAsync(ct);
        return job.ToDto();
    }

    // Normalerweise ist hier nichts reserviert. Nur wenn ein Start zwischen Schritt 2 und 3 abgebrochen ist, bliebe
    // die Ware sonst für immer gesperrt.
    private Task ReleaseLeftoversAsync(Guid id, CancellationToken ct) => reservations.ReleaseAsync(id, lost: [], ct);

    private IQueryable<Job> LoadJob(bool tracking)
    {
        var query = db.Jobs
            .Include(j => j.Items).ThenInclude(i => i.Recipe).ThenInclude(r => r.CookingSteps)
            .Include(j => j.Items).ThenInclude(i => i.Recipe).ThenInclude(r => r.Ingredients)
            .AsSplitQuery();

        return tracking ? query : query.AsNoTracking();
    }

    private async Task EnsureRecipesExistAsync(IReadOnlyList<JobItemInput> items, CancellationToken ct)
    {
        var requestedIds = items.Select(i => i.RecipeId).Distinct().ToList();
        if (requestedIds.Count == 0)
            return;

        var existingIds = await db.Recipes
            .Where(r => requestedIds.Contains(r.Id))
            .Select(r => r.Id)
            .ToListAsync(ct);

        var missing = requestedIds.Except(existingIds).ToList();
        if (missing.Count > 0)
            throw new ArgumentException(T($"Unbekannte RecipeIds: {string.Join(", ", missing)}"));
    }
}
