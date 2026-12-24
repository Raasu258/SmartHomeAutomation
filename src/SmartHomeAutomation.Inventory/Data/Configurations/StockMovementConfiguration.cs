using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Data.Configurations;

internal sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.Unit).HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.Amount).HasPrecision(Quantity.Precision, Quantity.Scale);

        // Der Verlauf wird immer nach Zeit gelesen, meist für ein Produkt.
        builder.HasIndex(m => new { m.ProductId, m.OccurredAt });

        // Ohne Produkt ist der Verlauf wertlos, er darf das Löschen nicht blockieren.
        builder.HasOne<Product>().WithMany().HasForeignKey(m => m.ProductId).OnDelete(DeleteBehavior.Cascade);
    }
}
