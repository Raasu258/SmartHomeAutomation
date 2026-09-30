using Microsoft.EntityFrameworkCore;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Data;

internal sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    public const string Schema = "inventory";

    // Enthält Products und FoodProducts (TPH). Nur Lebensmittel: Products.OfType<FoodProduct>().
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StorageLocation> StorageLocations => Set<StorageLocation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InventoryDbContext).Assembly);
    }
}
