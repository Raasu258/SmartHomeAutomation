using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Settings;
using SmartHomeAutomation.Inventory.Data;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Application.Services;

internal sealed class InventorySettingsService(InventoryDbContext db) : IInventorySettingsService
{
    public async Task<InventorySettingsDto> GetAsync(CancellationToken ct = default)
    {
        var settings = await LoadAsync(tracking: false, ct);
        return new InventorySettingsDto(settings.StorageEnabled);
    }

    public async Task<InventorySettingsDto> UpdateAsync(UpdateInventorySettingsRequest request, CancellationToken ct = default)
    {
        var settings = await LoadAsync(tracking: true, ct);
        settings.Change(request.StorageEnabled);

        await db.SaveChangesAsync(ct);
        return new InventorySettingsDto(settings.StorageEnabled);
    }

    // Die Zeile legt die Migration an (Seed). Fehlt sie, ist die DB kaputt: ein 500 ist hier richtig.
    private async Task<InventorySettings> LoadAsync(bool tracking, CancellationToken ct)
    {
        var query = tracking ? db.Settings : db.Settings.AsNoTracking();
        return await query.SingleAsync(s => s.Id == InventorySettings.SingletonId, ct);
    }
}
