using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Runs;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

internal sealed class JobPlanService(RunPreparation preparation, IKitchenRunner runner) : IJobPlanService
{
    public async Task<JobPlanDto?> GetAsync(Guid jobId, CancellationToken ct = default)
    {
        // Wird gerade gekocht, zählt der Plan vom Start. Rezept oder Küche könnten sich seitdem geändert haben.
        // Ein Probelauf zählt nicht, danach ist ja nichts gekocht.
        if (runner.Current is { IsTest: false } run && run.JobId == jobId)
            return new JobPlanDto(run.Steps, run.CurrentStep, []);

        return await preparation.PlanAsync(jobId, ct) is { } plan
            ? new JobPlanDto(plan.Steps.Select(s => s.ToDto()).ToList(), CurrentStep: null, plan.Problems)
            : null;
    }
}
