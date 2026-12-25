using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Slot: Nummer des Fachs, siehe ShelfGrid.
// IsOut: Der Behälter ist gerade unterwegs, sein Fach ist leer.
// Was in Schrank, Kühlschrank oder Gefrierschrank der 3D-Küche liegt. Unit ist die DefaultUnit des Produkts.
// Unabhängig vom echten Bestand: Zum Ausprobieren darf hier auch Erfundenes liegen.
public sealed record StoredItemDto(Guid ProductId, string ProductName, MeasuringUnit? Unit, decimal Amount, bool IsFrozen, int Slot, bool IsOut);

// Amount 0 = herausnehmen. IsFrozen: welches Fach, zählt nur bei der Kühl-Gefrier-Kombi. null = liegen lassen, wo es ist.
public sealed record ChangeStoredItemRequest(decimal Amount, bool? IsFrozen = null);

public sealed record CopyStockRequest(Guid StorageLocationId);
