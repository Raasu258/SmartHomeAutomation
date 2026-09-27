using Domain.Helper;

namespace Domain.Entities;

internal class Ingredient
{
    public required string Name { get; set; }
    public Guid Id { get; init; }
	public MeasuringUnit Unit { get; set; }
    
}