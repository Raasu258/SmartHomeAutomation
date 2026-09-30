namespace SmartHomeAutomation.Inventory.Contracts.StorageLocations;

public sealed record UpdateStorageLocationRequest(string Name, StorageKind Kind);
