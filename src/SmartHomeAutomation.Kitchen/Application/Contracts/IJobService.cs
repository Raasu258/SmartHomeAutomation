using SmartHomeAutomation.Kitchen.Application.Contracts.Jobs;

namespace SmartHomeAutomation.Kitchen.Application.Contracts;

public interface IJobService
{
    Task<JobDto> CreateAsync(CreateJobRequest request, CancellationToken ct = default);
    Task<JobDto?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<JobSummaryDto>> GetAllAsync(CancellationToken ct = default);
    Task<JobDto?> UpdateAsync(Guid id, UpdateJobRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}
