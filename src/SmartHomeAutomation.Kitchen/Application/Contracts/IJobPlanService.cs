using SmartHomeAutomation.Kitchen.Contracts.Runs;

namespace SmartHomeAutomation.Kitchen.Application.Contracts;

public interface IJobPlanService
{
    // Die Checkliste eines Jobs: was die Küche tun wird und was von Hand zu tun ist. null = Job unbekannt.
    Task<JobPlanDto?> GetAsync(Guid jobId, CancellationToken ct = default);
}
