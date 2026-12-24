using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Data.Configurations;

internal sealed class StoredItemConfiguration : IEntityTypeConfiguration<StoredItem>
{
    public void Configure(EntityTypeBuilder<StoredItem> builder)
    {
        builder.HasKey(i => new { i.StationId, i.ProductId });   // jedes Produkt höchstens einmal pro Schrank
        builder.Property(i => i.Amount).HasPrecision(Quantity.Precision, Quantity.Scale);
        builder.HasIndex(i => i.ProductId);   // für "Wird das Produkt noch verwendet?"
    }
}
