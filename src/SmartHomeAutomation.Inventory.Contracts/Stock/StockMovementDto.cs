namespace SmartHomeAutomation.Inventory.Contracts.Stock;

// Amount hat ein Vorzeichen: +500 eingelagert, -200 verbraucht. Unit ist die Einheit von damals.
// JobId: gesetzt, wenn ein Job den Bestand geändert hat.
public sealed record StockMovementDto(
    Guid Id,
    Guid ProductId,
    string ProductName,
    StockMovementKind Kind,
    decimal Amount,
    MeasuringUnit Unit,
    DateTime OccurredAt,
    Guid? JobId);
