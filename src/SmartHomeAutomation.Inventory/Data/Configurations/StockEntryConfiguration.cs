using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Data.Configurations;

internal sealed class StockEntryConfiguration : IEntityTypeConfiguration<StockEntry>
{
    public void Configure(EntityTypeBuilder<StockEntry> builder)
    {
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Amount).HasPrecision(Quantity.Precision, Quantity.Scale);

        // Keine Navigation-Properties: Die Charge verweist auf Produkt und Lagerort, nicht umgekehrt.
        // Produkte werden nur archiviert, Cascade greift also praktisch nie (wie bei ProductBarcode).
        // Lagerort: Restrict, damit Bestand nie still verschwindet. Eine verständliche Meldung (409) statt des
        // Datenbankfehlers liefert der StorageLocationService, sobald er vorher prüft (Übung im inventory_stock_guide.md).
        builder.HasOne<Product>().WithMany().HasForeignKey(e => e.ProductId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<StorageLocation>().WithMany().HasForeignKey(e => e.StorageLocationId).OnDelete(DeleteBehavior.Restrict);
    }
}
