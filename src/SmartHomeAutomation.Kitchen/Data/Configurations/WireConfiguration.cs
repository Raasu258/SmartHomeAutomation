using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Data.Configurations;

internal sealed class WireConfiguration : IEntityTypeConfiguration<Wire>
{
    public void Configure(EntityTypeBuilder<Wire> builder)
    {
        builder.HasKey(w => new { w.StationId, w.Signal });
        builder.Property(w => w.Signal).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(w => new { w.ControllerId, w.Pin }).IsUnique();   // ein Pin, eine Leitung

        // Steuerung gelöscht: Ihre Geräte bleiben stehen, nur die Leitungen sind weg.
        builder.HasOne<Station>().WithMany().HasForeignKey(w => w.ControllerId).OnDelete(DeleteBehavior.Cascade);
    }
}
