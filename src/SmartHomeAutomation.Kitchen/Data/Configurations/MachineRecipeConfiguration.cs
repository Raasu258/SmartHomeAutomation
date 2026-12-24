using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Data.Configurations;

internal sealed class MachineRecipeConfiguration : IEntityTypeConfiguration<MachineRecipe>
{
    public void Configure(EntityTypeBuilder<MachineRecipe> builder)
    {
        builder.ToTable("MachineRecipes");
        builder.Property(m => m.Id).ValueGeneratedNever();

        // Die Beziehung zum Rezept steht in RecipeConfiguration.
        builder.HasMany(m => m.Steps)
            .WithOne()
            .HasForeignKey(s => s.MachineRecipeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
