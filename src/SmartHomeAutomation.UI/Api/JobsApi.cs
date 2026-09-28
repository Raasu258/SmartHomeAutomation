using SmartHomeAutomation.Kitchen.Contracts.Jobs;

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
}
