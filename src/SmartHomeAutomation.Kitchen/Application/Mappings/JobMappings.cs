using SmartHomeAutomation.Kitchen.Contracts.Jobs;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application.Mappings;

internal static class JobMappings
{
    // Erwartet einen Job mit geladenen Items inkl. Recipe und dessen CookingSteps.
    public static JobDto ToDto(this Job job) => new(
        job.Id,
        job.Name,
        job.Description,
        job.DueDate,
        job.CreatedAt,
        job.EstimatedDuration,
        job.Status,
        job.Items
            .OrderBy(i => i.Recipe.Name)
            .Select(i => new JobItemDto(i.RecipeId, i.Recipe.Name, i.Servings, i.Recipe.CookingTime))
            .ToList());
}
