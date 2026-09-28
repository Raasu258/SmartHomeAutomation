using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Data.Configurations;

internal sealed class JobItemConfiguration : IEntityTypeConfiguration<JobItem>
{
    public void Configure(EntityTypeBuilder<JobItem> builder)
    {
        // Ohne DbSet würde EF den Klassennamen (singular) als Tabellennamen nehmen.
        builder.ToTable("JobItems");

        builder.Property(i => i.Id).ValueGeneratedNever();

        // Pro Job jedes Rezept höchstens einmal (siehe Job.AddRecipe).
        builder.HasIndex(i => new { i.JobId, i.RecipeId }).IsUnique();

        // Recipe hat keine Navigation auf JobItem, daher wird die Beziehung hier konfiguriert.
        // Restrict: Ein Rezept, das noch in einem Job steckt, darf nicht gelöscht werden.
        builder.HasOne(i => i.Recipe)
            .WithMany()
            .HasForeignKey(i => i.RecipeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
