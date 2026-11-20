namespace SmartHomeAutomation.Inventory.Contracts.Stock;

// Verbrauchen: zieht von den Chargen ab, zuerst ablaufende zuerst. Unit darf jede Einheit sein, die sich in die
// DefaultUnit des Produkts umrechnen lässt, wie beim Einlagern.
public sealed record ConsumeStockRequest(decimal Amount, MeasuringUnit Unit);
