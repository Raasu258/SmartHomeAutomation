using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Data.Configurations;

internal sealed class StepIngredientConfiguration : IEntityTypeConfiguration<StepIngredient>
{
    public void Configure(EntityTypeBuilder<StepIngredient> builder)
    {
        // Ohne DbSet würde EF den Klassennamen (singular) als Tabellennamen nehmen.
        builder.ToTable("StepIngredients");

        // Zusammengesetzter Schlüssel: dieselbe Zutat höchstens einmal pro Schritt.
        builder.HasKey(u => new { u.CookingStepId, u.IngredientId });

        builder.Property(u => u.Amount).HasPrecision(Quantity.Precision, Quantity.Scale);

        // Wird die Zutat gelöscht, verschwindet auch ihre Zuordnung zu Schritten.
        // Postgres erlaubt diesen zweiten Cascade-Pfad (SQL Server würde hier meckern).
        builder.HasOne<Ingredient>()
            .WithMany()
            .HasForeignKey(u => u.IngredientId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
