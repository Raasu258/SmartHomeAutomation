using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Data.Configurations;

internal sealed class StorageLocationConfiguration : IEntityTypeConfiguration<StorageLocation>
{
    public void Configure(EntityTypeBuilder<StorageLocation> builder)
    {
        builder.Property(l => l.Id).ValueGeneratedNever();   // Id erzeugt die Entity selbst (CreateVersion7)

        builder.Property(l => l.Name).HasMaxLength(StorageLocation.MaxNameLength).UseCollation(InventoryDbContext.CaseInsensitive);
        builder.HasIndex(l => l.Name).IsUnique();

        builder.Property(l => l.Kind).HasConversion<string>().HasMaxLength(20);
    }
}
