using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Data;

internal sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    public const string Schema = "inventory";

    // Für Namen: "Milch" und "milch" gelten als gleich, im Unique-Index und bei Vergleichen in Abfragen.
    // ICU-Collation "nicht deterministisch, Stufe 2" = Groß-/Kleinschreibung egal, Akzente zählen (Müsli ≠ Musli).
    // Einschränkung von Postgres 17: LIKE geht auf solchen Spalten nicht. Gesucht wird bisher nur im Client.
    // Liegt in "public", nicht in "inventory": Npgsql schreibt nur "COLLATE case_insensitive" ohne Schema,
    // Postgres sucht dann im search_path, und dort steht standardmäßig nur "public".
    public const string CaseInsensitive = "case_insensitive";

    // Enthält Products und FoodProducts (TPH). Nur Lebensmittel: Products.OfType<FoodProduct>().
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StorageLocation> StorageLocations => Set<StorageLocation>();
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<ProductBarcode> ProductBarcodes => Set<ProductBarcode>();
    public DbSet<InventorySettings> Settings => Set<InventorySettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.HasCollation("public", CaseInsensitive, locale: "und-u-ks-level2", provider: "icu", deterministic: false);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InventoryDbContext).Assembly);
    }
}
