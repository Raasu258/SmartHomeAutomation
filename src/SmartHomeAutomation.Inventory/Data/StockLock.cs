using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace SmartHomeAutomation.Inventory.Data;

// Verhindert, dass zwei Geräte gleichzeitig dieselbe letzte Packung nehmen. Ohne Sperre lesen beide "1 da",
// beide halten das für genug, und beide buchen ab.
internal static class StockLock
{
    // Beliebige feste Zahl. Sie muss nur überall dieselbe sein.
    private const long Key = 7_276_001;

    // Startet eine Transaktion und wartet, bis kein anderer mehr am Bestand arbeitet. Postgres gibt die Sperre mit dem
    // Ende der Transaktion von selbst frei. Eine Sperre für den ganzen Bestand reicht: In einem Haushalt wartet
    // hier praktisch nie jemand.
    //
    // Nötig überall, wo Bestand weniger wird oder reserviert wird. Einlagern braucht sie nicht.
    public static async Task<IDbContextTransaction> LockStockAsync(this InventoryDbContext db, CancellationToken ct)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({Key})", ct);
        return transaction;
    }
}
