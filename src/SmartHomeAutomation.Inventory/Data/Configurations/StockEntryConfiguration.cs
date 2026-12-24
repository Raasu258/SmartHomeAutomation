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
        // Beide Restrict, damit Bestand nie still verschwindet. Produkte mit Bestand löscht der ProductCatalog nicht,
        // er merkt sie nur vor. Restrict ist die Absicherung dahinter.
        // Lagerorte mit Bestand lehnt der StorageLocationService vorher mit einer verständlichen Meldung ab (409).
        builder.HasOne<Product>().WithMany().HasForeignKey(e => e.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StorageLocation>().WithMany().HasForeignKey(e => e.StorageLocationId).OnDelete(DeleteBehavior.Restrict);
    }
}
