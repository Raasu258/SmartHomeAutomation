using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Domain;

// Verbrauchen über mehrere Chargen: zuerst ablaufende zuerst. Ohne DB, damit es sich direkt testen lässt.
internal static class StockConsumption
{
    // entries: alle Chargen eines Produkts. amount ist schon in dessen DefaultUnit.
    // reserved: so viel davon ist für laufende Jobs zurückgelegt und bleibt liegen.
    // Reicht der Bestand nicht, wird nichts abgezogen (ConflictException vor der ersten Änderung).
    public static void Consume(IReadOnlyList<StockEntry> entries, decimal amount, decimal reserved = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        EnsureFree(entries.Sum(e => e.Amount), amount, reserved);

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

    // Darf amount weg, ohne dass laufenden Jobs etwas fehlt? Gilt für jede Art, Bestand zu verringern.
    public static void EnsureFree(decimal available, decimal amount, decimal reserved)
    {
        if (available - reserved >= amount)
            return;

        var hint = reserved > 0 ? T($" (davon {reserved:0.###} für laufende Jobs reserviert)") : "";
        throw new ConflictException(T($"Nicht genug Bestand: {available:0.###} vorhanden{hint}, {amount:0.###} angefordert."));
    }
}
