using SmartHomeAutomation.Kitchen.Domain.Helper;

namespace SmartHomeAutomation.Kitchen.Domain.Entities;

internal class Ingredient
{
    public required string Name { get; set; }
    public Guid Id { get; init; }
	public MeasuringUnit Unit { get; set; }
    
}