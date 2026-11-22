using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Data.Configurations;

internal sealed class ProductBarcodeConfiguration : IEntityTypeConfiguration<ProductBarcode>
{
    public void Configure(EntityTypeBuilder<ProductBarcode> builder)
    {
        builder.Property(b => b.Id).ValueGeneratedNever();

        builder.Property(b => b.Code).HasMaxLength(ProductBarcode.MaxCodeLength);

        // Eindeutig ist ein Code pro Laden, ein GTIN (StoreId = NULL) nur einmal insgesamt.
        // Postgres behandelt NULLs in Unique-Indizes sonst als verschieden, dann ginge derselbe GTIN zweimal.
        // Code vorne, damit der Index auch die Suche "Code in allen Läden" abdeckt.
        builder.HasIndex(b => new { b.Code, b.StoreId }).IsUnique().AreNullsDistinct(false);

        // Keine Navigation-Properties: Der Barcode verweist auf Variante und Laden, nicht umgekehrt.
        // Variante gelöscht (auch über ein gelöschtes Produkt) → ihre Barcodes gehen mit. Läden: Löschen verweigert der Service,
        // solange Codes daran hängen. Restrict ist die Absicherung dahinter.
        builder.HasOne<ProductVariant>().WithMany().HasForeignKey(b => b.VariantId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Store>().WithMany().HasForeignKey(b => b.StoreId).OnDelete(DeleteBehavior.Restrict);
    }
}
