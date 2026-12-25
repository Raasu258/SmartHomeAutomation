using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Data.Configurations;

internal sealed class StationConfiguration : IEntityTypeConfiguration<Station>
{
    public void Configure(EntityTypeBuilder<Station> builder)
    {
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Name).HasMaxLength(Station.MaxNameLength);
        builder.Property(s => s.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.Capacity).HasPrecision(Quantity.Precision, Quantity.Scale);

        // Kein eigenes Ding mit Id, nur ein Wert aus sieben Zahlen: Spalten Placement_X, Placement_Y … in derselben Tabelle.
        builder.ComplexProperty(s => s.Placement);
        builder.ComplexProperty(s => s.Drive);   // ebenso, beide Spalten leer = kein Motor

        builder.HasMany(s => s.Contents).WithOne().HasForeignKey(i => i.StationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(s => s.Vessels).WithOne().HasForeignKey(v => v.StationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(s => s.Wires).WithOne().HasForeignKey(w => w.StationId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(s => s.ProductId);   // für "Wird das Produkt noch verwendet?"
    }
}
