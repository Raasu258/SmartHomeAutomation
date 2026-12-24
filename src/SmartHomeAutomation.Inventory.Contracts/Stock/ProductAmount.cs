namespace SmartHomeAutomation.Inventory.Contracts.Stock;

// "So viel von diesem Produkt." Für Reservieren und Verluste, wo mehrere Produkte auf einmal gemeint sind.
public sealed record ProductAmount(Guid ProductId, decimal Amount, MeasuringUnit Unit);
