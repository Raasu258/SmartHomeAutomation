using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Data.Configurations;

internal sealed class ProductCategoryConfiguration : IEntityTypeConfiguration<ProductCategory>
{
    public void Configure(EntityTypeBuilder<ProductCategory> builder)
    {
        builder.ToTable("ProductCategories");

        builder.Property(c => c.Id).ValueGeneratedNever();   // Id erzeugt die Entity selbst (CreateVersion7)

        builder.Property(c => c.Name).HasMaxLength(ProductCategory.MaxNameLength).UseCollation(InventoryDbContext.CaseInsensitive);
        builder.HasIndex(c => c.Name).IsUnique();
    }
}
