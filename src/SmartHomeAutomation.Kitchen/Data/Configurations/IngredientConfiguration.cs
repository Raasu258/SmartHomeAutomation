using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Data.Configurations;

internal sealed class IngredientConfiguration : IEntityTypeConfiguration<Ingredient>
{
    public void Configure(EntityTypeBuilder<Ingredient> builder)
    {
        builder.Property(i => i.Id).ValueGeneratedNever();

        builder.Property(i => i.Amount).HasPrecision(10, 3);
        builder.Property(i => i.Unit).HasConversion<string>().HasMaxLength(20);
        builder.Property(i => i.Note).HasMaxLength(Ingredient.MaxNoteLength);

        // Kein FK auf inventory."Products" (Modulgrenze), aber ein Index für "In welchen Rezepten steckt Produkt X?".
        builder.HasIndex(i => i.ProductId);
    }
}
