namespace SmartHomeAutomation.Inventory.Contracts.Stock;

// Eine Charge an einen anderen Lagerort umbuchen, Menge und MHD bleiben unverändert.
public sealed record MoveStockEntryRequest(Guid StorageLocationId);
