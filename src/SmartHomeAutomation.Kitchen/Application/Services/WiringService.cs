using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Application.Cooking;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Data;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Services;

internal sealed class WiringService(KitchenDbContext db, IKitchenRunner runner, KitchenClock clock) : IWiringService
{
    public async Task<bool> ConnectAsync(Guid stationId, Guid? controllerId, CancellationToken ct = default)
    {
        if (await FindForChangeAsync(stationId, ct) is not { } station)
            return false;

        if (controllerId is { } id)
        {
            var controller = await db.Stations.FirstOrDefaultAsync(s => s.Id == id, ct)
                             ?? throw new ArgumentException(T("Diese Steuerung gibt es nicht."));
            station.Connect(controller, await GetUsedPinsAsync(id, ct));
            if (!station.IsSimulated)
                clock.Speed = 1;   // echte Geräte kennen keinen Zeitraffer
        }
        else
        {
            station.Disconnect();
        }
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> ChangePinAsync(Guid stationId, Signal signal, int pin, CancellationToken ct = default)
    {
        if (await FindForChangeAsync(stationId, ct) is not { } station)
            return false;
        if (station.ControllerId is not { } controllerId)
            throw new ConflictException(T($"'{station.DisplayName}' hängt an keiner Steuerung."));

        station.ChangePin(signal, pin, await GetUsedPinsAsync(controllerId, ct));
        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task<Station?> FindForChangeAsync(Guid id, CancellationToken ct)
    {
        if (runner.IsActive)
            throw new ConflictException(T("Während gekocht wird, lässt sich die Küche nicht umbauen."));
        return await db.Stations.Include(s => s.Wires).FirstOrDefaultAsync(s => s.Id == id, ct);
    }

    private Task<List<int>> GetUsedPinsAsync(Guid controllerId, CancellationToken ct) =>
        db.Wires.Where(w => w.ControllerId == controllerId).Select(w => w.Pin).ToListAsync(ct);
}
