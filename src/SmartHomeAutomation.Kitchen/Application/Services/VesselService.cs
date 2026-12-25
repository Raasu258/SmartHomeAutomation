using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;
using SmartHomeAutomation.Kitchen.Data;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Services;

internal sealed class VesselService(KitchenDbContext db, IKitchenRunner runner) : IVesselService
{
    public async Task<bool> AddAsync(Guid stationId, VesselKind kind, CancellationToken ct = default)
    {
        EnumGuard.ThrowIfUndefined(kind);
        EnsureNotCooking();
        if (await db.Stations.WithParts().FirstOrDefaultAsync(s => s.Id == stationId, ct) is not { } station)
            return false;

        station.AddVessel(kind, await db.NextVesselNumberAsync(kind, ct));
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        EnsureNotCooking();
        return await db.Vessels.Where(v => v.Id == id).ExecuteDeleteAsync(ct) > 0;
    }

    public async Task<bool> WashAsync(Guid id, CancellationToken ct = default)
    {
        EnsureNotCooking();
        if (await db.Vessels.FirstOrDefaultAsync(v => v.Id == id, ct) is not { } vessel)
            return false;
        vessel.Wash();
        await db.SaveChangesAsync(ct);
        return true;
    }

    // Für den KitchenRunner: Ein Schritt ist geschafft, das ist der neue Stand.
    public async Task ApplyAsync(IReadOnlyList<VesselState> states, CancellationToken ct = default)
    {
        var ids = states.Select(s => s.Id).ToList();
        foreach (var vessel in await db.Vessels.Where(v => ids.Contains(v.Id)).ToListAsync(ct))
            vessel.Apply(states.First(s => s.Id == vessel.Id));
        await db.SaveChangesAsync(ct);
    }

    private void EnsureNotCooking()
    {
        if (runner.IsActive)
            throw new ConflictException(T("Während gekocht wird, lassen sich Töpfe und Dosen nicht ändern."));
    }
}
