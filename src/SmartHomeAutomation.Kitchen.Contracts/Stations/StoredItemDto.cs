using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Was in Schrank, Kühlschrank oder Gefrierschrank der 3D-Küche liegt. Unit ist die DefaultUnit des Produkts.
// Unabhängig vom echten Bestand: Zum Ausprobieren darf hier auch Erfundenes liegen.
public sealed record StoredItemDto(Guid ProductId, string ProductName, MeasuringUnit? Unit, decimal Amount);

// Amount 0 = herausnehmen
public sealed record ChangeStoredItemRequest(decimal Amount);

public sealed record CopyStockRequest(Guid StorageLocationId);
