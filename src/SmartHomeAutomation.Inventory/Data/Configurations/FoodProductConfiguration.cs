using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Data.Configurations;

internal sealed class FoodProductConfiguration : IEntityTypeConfiguration<FoodProduct>
{
    public void Configure(EntityTypeBuilder<FoodProduct> builder)
    {
        builder.Property(f => f.Category).HasConversion<string>().HasMaxLength(20);
        builder.Property(f => f.Diet).HasConversion<string>().HasMaxLength(20);
        builder.Property(f => f.Dosing).HasConversion<string>().HasMaxLength(20);

        // Primitive Collection: landet in Postgres als text[]-Spalte, keine eigene Tabelle.
        builder.PrimitiveCollection(f => f.Allergens)
            .HasField("_allergens")
            .ElementType(e => e.HasConversion<string>());
    }
}
