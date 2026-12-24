using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Kitchen.Contracts.Recipes;

// Eine Zeile pro Produkt. Beide Mengen in Unit. Available zählt nur freien Bestand, ohne Reservierungen laufender Jobs.
public sealed record IngredientAvailabilityDto(
    Guid ProductId,
    string ProductName,
    decimal Required,
    decimal Available,
    MeasuringUnit Unit)
{
    public bool IsEnough => Available >= Required;
}
