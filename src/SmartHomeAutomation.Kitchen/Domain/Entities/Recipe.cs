using SmartHomeAutomation.Kitchen.Domain.Helper;

namespace SmartHomeAutomation.Kitchen.Domain.Entities;

internal class Recipe
{
    public required string Name { get; set; }
    public Guid Id { get; init; }
    public string? Description { get; set; }
    public List<Ingredient>? Ingredients { get; set; } = [];
    public List<CookingStep> CookingSteps { get; set; } = [];
    public List<Allergen> Allergens { get; set; } = [];
    
    public DateTime CreatedAt { get; set; }
    public string Creator { get; set; }
    
    public TimeSpan CookingTime => 
        CookingSteps?.Aggregate(TimeSpan.Zero, (total, step) => total + step.Duration) ?? TimeSpan.Zero;
    
    
    
}