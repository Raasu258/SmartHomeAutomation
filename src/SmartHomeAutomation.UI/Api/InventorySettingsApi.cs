using SmartHomeAutomation.Inventory.Contracts.Settings;

namespace SmartHomeAutomation.UI.Api;

public sealed class InventorySettingsApi(IHttpClientFactory factory) : ApiClientBase(factory)
{
    private const string Base = "api/inventory/settings";

    public Task<InventorySettingsDto> GetAsync(CancellationToken ct = default) =>
        GetAsync<InventorySettingsDto>(Base, ct);

    public Task<InventorySettingsDto> UpdateAsync(UpdateInventorySettingsRequest request, CancellationToken ct = default) =>
        PutAsync<InventorySettingsDto>(Base, request, ct);
}
