using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel.Images;

namespace SmartHomeAutomation.Kitchen.Data.Configurations;

internal sealed class RecipeConfiguration : IEntityTypeConfiguration<Recipe>
{
    public void Configure(EntityTypeBuilder<Recipe> builder)
    {
        // Die Id erzeugt der Konstruktor. Ohne ValueGeneratedNever hielte EF neue Entities
        // mit gesetzter Id für bereits existierend (UPDATE statt INSERT).
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.Name).HasMaxLength(Recipe.MaxNameLength);
        builder.Property(r => r.Description).HasMaxLength(Recipe.MaxDescriptionLength);
        builder.Property(r => r.Creator).HasMaxLength(Recipe.MaxCreatorLength);

        // Berechnete Werte, keine Spalten.
        builder.Ignore(r => r.CookingTime);

        // Beziehungen von der "One"-Seite aus. EF findet die Backing Fields
        // _ingredients / _cookingSteps per Namenskonvention.
        builder.HasMany(r => r.Ingredients)
            .WithOne()
            .HasForeignKey(i => i.RecipeId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(r => r.CookingSteps)
            .WithOne()
            .HasForeignKey(s => s.RecipeId)
            .OnDelete(DeleteBehavior.Cascade);

        // Höchstens ein Maschinenrezept pro Rezept. HasOne/WithOne legt dafür einen eindeutigen Index an.
        builder.HasOne(r => r.MachineRecipe)
            .WithOne()
            .HasForeignKey<MachineRecipe>(m => m.RecipeId)
            .OnDelete(DeleteBehavior.Cascade);

        // Fehlt das Bild, bleibt das Rezept. Das Bild beim Löschen des Rezepts mitzunehmen, erledigt der RecipeService.
        builder.HasOne<StoredImage>()
            .WithMany()
            .HasForeignKey(r => r.ImageId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
