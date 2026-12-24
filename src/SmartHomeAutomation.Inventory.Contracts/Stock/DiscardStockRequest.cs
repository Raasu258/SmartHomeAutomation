namespace SmartHomeAutomation.Inventory.Contracts.Stock;

// Entsorgen: Menge aus genau dieser Charge ausbuchen (verdorben, verschüttet). Anders als beim Verbrauchen
// sucht sich der Server die Charge nicht selbst aus.
public sealed record DiscardStockRequest(decimal Amount, MeasuringUnit Unit);
