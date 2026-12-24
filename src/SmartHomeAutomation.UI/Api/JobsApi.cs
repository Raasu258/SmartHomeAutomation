using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Kitchen.Contracts.Jobs;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.Kitchen.Contracts.Runs;

namespace SmartHomeAutomation.UI.Api;

public sealed class JobsApi(IHttpClientFactory factory) : ApiClientBase(factory)
{
    private const string Base = "api/kitchen/jobs";

    public Task<IReadOnlyList<JobSummaryDto>> GetAllAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<JobSummaryDto>>(Base, ct);

    public Task<JobDto?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        FindAsync<JobDto>($"{Base}/{id}", ct);

    public Task<JobDto> CreateAsync(CreateJobRequest request, CancellationToken ct = default) =>
        PostAsync<JobDto>(Base, request, ct);

    public Task<JobDto> UpdateAsync(Guid id, UpdateJobRequest request, CancellationToken ct = default) =>
        PutAsync<JobDto>($"{Base}/{id}", request, ct);

    public Task DeleteAsync(Guid id, CancellationToken ct = default) => DeleteAsync($"{Base}/{id}", ct);

    // Reserviert die Zutaten. Fehlt etwas → ApiException (409), die Meldung nennt alles, was fehlt.
    public Task<JobDto> StartAsync(Guid id, CancellationToken ct = default) => PostAsync<JobDto>($"{Base}/{id}/start", new { }, ct);
    public Task<JobDto> CompleteAsync(Guid id, CancellationToken ct = default) => PostAsync<JobDto>($"{Base}/{id}/complete", new { }, ct);
    public Task<JobDto> CancelAsync(Guid id, CancellationToken ct = default) => PostAsync<JobDto>($"{Base}/{id}/cancel", new { }, ct);

    public Task<JobDto> FailAsync(Guid id, FailJobRequest request, CancellationToken ct = default) =>
        PostAsync<JobDto>($"{Base}/{id}/fail", request, ct);

    public Task<IReadOnlyList<ProductAmount>> GetReservedAsync(Guid id, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<ProductAmount>>($"{Base}/{id}/reserved", ct);

    public Task<JobPlanDto?> GetPlanAsync(Guid id, CancellationToken ct = default) =>
        FindAsync<JobPlanDto>($"{Base}/{id}/plan", ct);

    public Task<IReadOnlyList<IngredientAvailabilityDto>> GetAvailabilityAsync(Guid id, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<IngredientAvailabilityDto>>($"{Base}/{id}/availability", ct);
}
