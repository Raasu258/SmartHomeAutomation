using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.SharedKernel.Images;

namespace SmartHomeAutomation.Inventory.Data.Configurations;

// Tabelle inventory."Images". Kitchen hat mit derselben Klasse eine eigene Tabelle im eigenen Schema.
internal sealed class StoredImageConfiguration : IEntityTypeConfiguration<StoredImage>
{
    public void Configure(EntityTypeBuilder<StoredImage> builder)
    {
        builder.ToTable("Images");
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.ContentType).HasMaxLength(StoredImage.MaxContentTypeLength);
    }
}
