using SmartHomeAutomation.Inventory.Contracts.Stores;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Application.Mappings;

internal static class StoreMappings
{
    public static StoreDto ToDto(this Store store) => new(store.Id, store.Name);
}
