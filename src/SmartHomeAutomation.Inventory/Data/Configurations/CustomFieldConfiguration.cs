using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Data.Configurations;

internal sealed class CustomFieldConfiguration : IEntityTypeConfiguration<CustomField>
{
    public void Configure(EntityTypeBuilder<CustomField> builder)
    {
        builder.Property(f => f.Id).ValueGeneratedNever();   // Id erzeugt die Entity selbst (CreateVersion7)

        builder.Property(f => f.Name).HasMaxLength(CustomField.MaxNameLength).UseCollation(InventoryDbContext.CaseInsensitive);
        builder.HasIndex(f => f.Name).IsUnique();

        builder.Property(f => f.Type).HasConversion<string>().HasMaxLength(20);
    }
}
