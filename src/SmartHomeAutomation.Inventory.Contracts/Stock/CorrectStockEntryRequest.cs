namespace SmartHomeAutomation.Inventory.Contracts.Stock;

// Korrigieren: So viel ist wirklich da (nachgezählt oder vertippt). Ersetzt Menge und MHD, null = kein MHD.
public sealed record CorrectStockEntryRequest(decimal Amount, MeasuringUnit Unit, DateOnly? BestBefore);
