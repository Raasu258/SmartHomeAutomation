using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Domain;

// Verbrauchen über mehrere Chargen: zuerst ablaufende zuerst. Ohne DB, damit es sich direkt testen lässt.
internal static class StockConsumption
{
    // entries: alle Chargen eines Produkts. amount ist schon in dessen DefaultUnit.
    // Reicht der Bestand nicht, wird nichts abgezogen (ConflictException vor der ersten Änderung).
    public static void Consume(IReadOnlyList<StockEntry> entries, decimal amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);

        var available = entries.Sum(e => e.Amount);
        if (available < amount)
            throw new ConflictException($"Nicht genug Bestand: {available:0.###} vorhanden, {amount:0.###} angefordert.");

        // Früheres MHD zuerst. "is null" sortiert false vor true, Chargen ohne MHD landen damit hinten.
        // Bei gleichem MHD die ältere Charge. Dieselbe Reihenfolge wie in StockService.GetAllAsync.
        var ordered = entries
            .OrderBy(e => e.BestBefore is null)
            .ThenBy(e => e.BestBefore)
            .ThenBy(e => e.StockedAt);

        var remaining = amount;
        foreach (var entry in ordered)
        {
            if (remaining == 0)
                break;
            remaining -= entry.Consume(remaining);
        }
    }
}
