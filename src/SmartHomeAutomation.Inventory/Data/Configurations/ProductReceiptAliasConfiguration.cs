using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Data.Configurations;

internal sealed class ProductReceiptAliasConfiguration : IEntityTypeConfiguration<ProductReceiptAlias>
{
    public void Configure(EntityTypeBuilder<ProductReceiptAlias> builder)
    {
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Text).HasMaxLength(ProductReceiptAlias.MaxTextLength);

        // Ein Text bedeutet pro Laden genau eine Variante. StoreId vorne: Gesucht wird immer "alle Texte eines Bons in einem Laden".
        builder.HasIndex(a => new { a.StoreId, a.Text }).IsUnique();

        // Anders als bei Laden-Codes (StoreService verweigert das Löschen): Die Zuordnungen sind nur gelernt,
        // nicht von Hand gepflegt. Ohne Laden oder Variante sind sie wertlos und dürfen still mitgehen.
        builder.HasOne<ProductVariant>().WithMany().HasForeignKey(a => a.VariantId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Store>().WithMany().HasForeignKey(a => a.StoreId).OnDelete(DeleteBehavior.Cascade);
    }
}
