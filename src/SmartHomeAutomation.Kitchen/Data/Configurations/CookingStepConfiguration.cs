using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Data.Configurations;

internal sealed class CookingStepConfiguration : IEntityTypeConfiguration<CookingStep>
{
    public void Configure(EntityTypeBuilder<CookingStep> builder)
    {
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.Name).HasMaxLength(CookingStep.MaxNameLength);
        builder.Property(s => s.Description).HasMaxLength(CookingStep.MaxDescriptionLength);

        builder.HasMany(s => s.UsedIngredients)
            .WithOne()
            .HasForeignKey(u => u.CookingStepId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
