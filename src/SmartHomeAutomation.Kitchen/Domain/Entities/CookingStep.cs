namespace SmartHomeAutomation.Kitchen.Domain.Entities;

internal class CookingStep
{
    public required string Name { get; set; }
    public Guid Id { get; init; }
    public string? Description { get; set; }
	public Dictionary<Ingredient, float>? Ingredients { get; set; } = [];
    
    public TimeSpan Duration { get; set; }
    
    public DateTime CreatedAt { get; set; }
    
}