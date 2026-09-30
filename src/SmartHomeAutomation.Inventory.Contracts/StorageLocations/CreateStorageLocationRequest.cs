namespace SmartHomeAutomation.Inventory.Contracts.StorageLocations;

public sealed record CreateStorageLocationRequest(string Name, StorageKind Kind);
