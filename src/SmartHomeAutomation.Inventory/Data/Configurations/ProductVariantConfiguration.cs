using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Data.Configurations;

internal sealed class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> builder)
    {
        builder.Property(v => v.Id).ValueGeneratedNever();

        builder.Property(v => v.Name).HasMaxLength(ProductVariant.MaxNameLength).UseCollation(InventoryDbContext.CaseInsensitive);
        builder.Property(v => v.Brand).HasMaxLength(ProductVariant.MaxBrandLength);
        builder.Property(v => v.PackageSize).HasPrecision(Quantity.Precision, Quantity.Scale);

        // Namen sind pro Produkt eindeutig ("15er" darf es bei Toffifee nur einmal geben, bei Duplo aber auch).
        // ProductId vorne: Gelistet wird immer "alle Varianten eines Produkts".
        builder.HasIndex(v => new { v.ProductId, v.Name }).IsUnique();

        // Produkt endgültig gelöscht → seine Varianten gehen mit, und mit ihnen Barcodes und Bon-Texte.
        builder.HasOne<Product>().WithMany().HasForeignKey(v => v.ProductId).OnDelete(DeleteBehavior.Cascade);
    }
}
