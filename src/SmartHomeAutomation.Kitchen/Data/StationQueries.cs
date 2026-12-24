using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Data;

internal static class StationQueries
{
    // Mit Inhalt und Leitungen. Getrennt abgefragt, sonst käme jede Leitung einmal pro Produkt im Schrank.
    public static IQueryable<Station> WithParts(this IQueryable<Station> stations) =>
        stations.Include(s => s.Contents).Include(s => s.Wires).AsSplitQuery();
}
