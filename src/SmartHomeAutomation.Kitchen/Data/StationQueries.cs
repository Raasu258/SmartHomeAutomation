using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Data;

internal static class StationQueries
{
    // Mit Inhalt, Töpfen, Dosen und Leitungen. Getrennt abgefragt, sonst käme jede Leitung einmal pro Produkt im Schrank.
    public static IQueryable<Station> WithParts(this IQueryable<Station> stations) =>
        stations.Include(s => s.Contents).Include(s => s.Vessels).Include(s => s.Wires).AsSplitQuery();

    public static async Task<int> NextVesselNumberAsync(this KitchenDbContext db, VesselKind kind, CancellationToken ct) =>
        (await db.Vessels.Where(v => v.Kind == kind).MaxAsync(v => (int?)v.Number, ct) ?? 0) + 1;
}
