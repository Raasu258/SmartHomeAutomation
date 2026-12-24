using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Data.Configurations;

internal sealed class ShoppingItemConfiguration : IEntityTypeConfiguration<ShoppingItem>
{
    public void Configure(EntityTypeBuilder<ShoppingItem> builder)
    {
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.Text).HasMaxLength(ShoppingItem.MaxTextLength);
        builder.Property(i => i.Amount).HasPrecision(Quantity.Precision, Quantity.Scale);
        builder.Property(i => i.Unit).HasConversion<string>().HasMaxLength(20);

        // Ein Produkt steht höchstens einmal auf der Liste. Freier Text hat null, davon darf es beliebig viele geben.
        builder.HasIndex(i => i.ProductId).IsUnique();
    }
}
