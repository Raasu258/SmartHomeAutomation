using SmartHomeAutomation.Inventory.Contracts.StorageLocations;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Application.Mappings;

internal static class StorageLocationMappings
{
    public static StorageLocationDto ToDto(this StorageLocation location) =>
        new(location.Id, location.Name, location.Kind);
}
