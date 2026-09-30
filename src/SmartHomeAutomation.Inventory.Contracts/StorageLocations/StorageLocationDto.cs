namespace SmartHomeAutomation.Inventory.Contracts.StorageLocations;

public sealed record StorageLocationDto(Guid Id, string Name, StorageKind Kind);
