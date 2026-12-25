using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Data.Configurations;

internal sealed class ProductTranslationConfiguration : IEntityTypeConfiguration<ProductTranslation>
{
    public void Configure(EntityTypeBuilder<ProductTranslation> builder)
    {
        // Ohne DbSet würde EF den Klassennamen (singular) als Tabellennamen nehmen.
        builder.ToTable("ProductTranslations");

        // Pro Produkt und Sprache höchstens ein Name.
        builder.HasKey(t => new { t.ProductId, t.Language });

        builder.Property(t => t.Language).HasMaxLength(10);
        builder.Property(t => t.Name).HasMaxLength(Product.MaxNameLength);
    }
}
