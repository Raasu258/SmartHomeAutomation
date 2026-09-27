namespace Domain.Entities;

internal class Job
{
    public required string Name { get; set; }
    public Guid Id { get; init; }
    public string? Description { get; set; }
    public List<Recipe> Orders { get; set; }
    public TimeSpan EstimatedDuration => Orders.Aggregate(TimeSpan.Zero, (total, recipe) => total + recipe.CookingTime);
    
	public DateTime DueDate { get; set; }
    
    public DateTime CreatedAt { get; set; }
}