using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Application.Contracts.Jobs;
using SmartHomeAutomation.Kitchen.Application.Mappings;
using SmartHomeAutomation.Kitchen.Data;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application.Services;

internal sealed class JobService(KitchenDbContext db) : IJobService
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
            .Select(j => new JobSummaryDto(j.Id, j.Name, j.DueDate, j.Items.Count))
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
        // JobItems löscht Postgres per ON DELETE CASCADE.
        var deleted = await db.Jobs.Where(j => j.Id == id).ExecuteDeleteAsync(ct);
        return deleted > 0;
    }

    private IQueryable<Job> LoadJob(bool tracking)
    {
        var query = db.Jobs
            .Include(j => j.Items).ThenInclude(i => i.Recipe).ThenInclude(r => r.CookingSteps)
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
            throw new ArgumentException($"Unbekannte RecipeIds: {string.Join(", ", missing)}");
    }
}
