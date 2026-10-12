using SmartHomeAutomation.Inventory.Contracts.Settings;

namespace SmartHomeAutomation.Inventory.Application.Contracts;

public interface IInventorySettingsService
{
    Task<InventorySettingsDto> GetAsync(CancellationToken ct = default);
    Task<InventorySettingsDto> UpdateAsync(UpdateInventorySettingsRequest request, CancellationToken ct = default);
}
