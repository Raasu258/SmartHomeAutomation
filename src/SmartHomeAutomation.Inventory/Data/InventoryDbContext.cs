using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel.Images;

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
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<StockEntry> StockEntries => Set<StockEntry>();
    public DbSet<StockReservation> StockReservations => Set<StockReservation>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    // Nur die Definitionen. Die Werte hängen an Product und werden über Products geladen.
    public DbSet<CustomField> CustomFields => Set<CustomField>();
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<ProductVariant> ProductVariants => Set<ProductVariant>();
    public DbSet<ProductBarcode> ProductBarcodes => Set<ProductBarcode>();
    public DbSet<ProductReceiptAlias> ProductReceiptAliases => Set<ProductReceiptAlias>();
    public DbSet<InventorySettings> Settings => Set<InventorySettings>();
    public DbSet<StoredImage> Images => Set<StoredImage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.HasCollation("public", CaseInsensitive, locale: "und-u-ks-level2", provider: "icu", deterministic: false);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InventoryDbContext).Assembly);
    }
}
