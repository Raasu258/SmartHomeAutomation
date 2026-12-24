using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Kitchen.Contracts.Shopping;

// ProductId gesetzt = von der App berechnet, dann ist auch Amount/Unit gesetzt. Sonst freier Text vom Nutzer.
public sealed record ShoppingItemDto(Guid Id, string Text, Guid? ProductId, decimal? Amount, MeasuringUnit? Unit, bool IsDone);
