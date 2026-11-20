using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Data.Configurations;

internal sealed class ProductBarcodeConfiguration : IEntityTypeConfiguration<ProductBarcode>
{
    public void Configure(EntityTypeBuilder<ProductBarcode> builder)
    {
        builder.Property(b => b.Id).ValueGeneratedNever();

        builder.Property(b => b.Code).HasMaxLength(ProductBarcode.MaxCodeLength);
        builder.Property(b => b.Brand).HasMaxLength(ProductBarcode.MaxBrandLength);
        builder.Property(b => b.PackageSize).HasPrecision(Quantity.Precision, Quantity.Scale);

        // Eindeutig ist ein Code pro Laden, ein GTIN (StoreId = NULL) nur einmal insgesamt.
        // Postgres behandelt NULLs in Unique-Indizes sonst als verschieden, dann ginge derselbe GTIN zweimal.
        // Code vorne, damit der Index auch die Suche "Code in allen Läden" abdeckt.
        builder.HasIndex(b => new { b.Code, b.StoreId }).IsUnique().AreNullsDistinct(false);

        // Keine Navigation-Properties: Der Barcode verweist auf Produkt und Laden, nicht umgekehrt.
        // Produkt endgültig gelöscht (ProductCatalog.DeleteAsync) → seine Barcodes gehen mit. Läden: Löschen verweigert der Service,
        // solange Codes daran hängen. Restrict ist die Absicherung dahinter.
        builder.HasOne<Product>().WithMany().HasForeignKey(b => b.ProductId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Store>().WithMany().HasForeignKey(b => b.StoreId).OnDelete(DeleteBehavior.Restrict);
    }
}
