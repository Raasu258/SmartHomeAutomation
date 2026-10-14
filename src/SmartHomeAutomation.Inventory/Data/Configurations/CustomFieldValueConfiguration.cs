using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Data.Configurations;

internal sealed class CustomFieldValueConfiguration : IEntityTypeConfiguration<CustomFieldValue>
{
    public void Configure(EntityTypeBuilder<CustomFieldValue> builder)
    {
        // Ohne DbSet würde EF den Klassennamen (singular) als Tabellennamen nehmen.
        builder.ToTable("CustomFieldValues");

        builder.Property(v => v.Id).ValueGeneratedNever();

        builder.Property(v => v.Value).HasMaxLength(CustomFieldValue.MaxValueLength);

        // Pro Produkt jedes Feld höchstens einmal.
        builder.HasIndex(v => new { v.ProductId, v.CustomFieldId }).IsUnique();

        // Feld löschen → seine Werte bei allen Produkten verschwinden mit.
        builder.HasOne<CustomField>()
            .WithMany()
            .HasForeignKey(v => v.CustomFieldId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
