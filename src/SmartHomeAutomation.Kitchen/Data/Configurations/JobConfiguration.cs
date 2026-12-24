using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Data.Configurations;

internal sealed class JobConfiguration : IEntityTypeConfiguration<Job>
{
    public void Configure(EntityTypeBuilder<Job> builder)
    {
        builder.Property(j => j.Id).ValueGeneratedNever();

        builder.Property(j => j.Name).HasMaxLength(Job.MaxNameLength);
        builder.Property(j => j.Description).HasMaxLength(Job.MaxDescriptionLength);

        // Als Text wie alle Enums. Concurrency-Token: Drücken zwei Geräte gleichzeitig "Fertig" und "Abbrechen",
        // gewinnt das erste. Das zweite bekommt einen 409, statt den Status still zu überschreiben.
        builder.Property(j => j.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();

        builder.Ignore(j => j.EstimatedDuration);

        builder.HasMany(j => j.Items)
            .WithOne()
            .HasForeignKey(i => i.JobId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
