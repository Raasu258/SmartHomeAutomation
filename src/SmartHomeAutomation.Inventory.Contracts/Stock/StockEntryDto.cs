namespace SmartHomeAutomation.Inventory.Contracts.Stock;

// Eine Charge. Amount ist in Unit angegeben, das ist immer die DefaultUnit des Produkts.
// BestBefore = null: kein MHD. StockedAt ist UTC.
public sealed record StockEntryDto(
    Guid Id,
    Guid ProductId,
    Guid StorageLocationId,
    decimal Amount,
    MeasuringUnit Unit,
    DateOnly? BestBefore,
    DateTime StockedAt);
