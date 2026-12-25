using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Inventory.Domain.Entities;
using SmartHomeAutomation.SharedKernel;
using SmartHomeAutomation.SharedKernel.Images;

namespace SmartHomeAutomation.Inventory.Data.Configurations;

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        // TPH (Table per Hierarchy): Product und FoodProduct teilen sich EINE Tabelle "Products".
        // Die Spalte "Type" sagt EF beim Laden, welche Klasse es erzeugen soll.
        // Spalten, die nur FoodProduct hat, sind automatisch nullable.
        builder.HasDiscriminator<string>("Type")
            .HasValue<Product>("Product")
            .HasValue<FoodProduct>("Food");
        builder.Property<string>("Type").HasMaxLength(20);

        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.Name).HasMaxLength(Product.MaxNameLength).UseCollation(InventoryDbContext.CaseInsensitive);
        builder.HasIndex(p => p.Name).IsUnique();

        builder.Property(p => p.DefaultUnit).HasConversion<string>().HasMaxLength(20);
        
        builder.Property(p => p.Origin).HasConversion<string>().HasMaxLength(30);

        builder.Property(p => p.MinimumStock).HasPrecision(Quantity.Precision, Quantity.Scale);

        // Wird der Lagerort gelöscht, verliert das Produkt nur seinen Standard-Ort (SET NULL), nicht sich selbst.
        builder.HasOne<StorageLocation>()
            .WithMany()
            .HasForeignKey(p => p.DefaultStorageLocationId)
            .OnDelete(DeleteBehavior.SetNull);

        // Die Werte der Zusatzfelder gehören zum Produkt. EF findet das Backing Field _customFieldValues per Namenskonvention.
        builder.HasMany(p => p.CustomFieldValues)
            .WithOne()
            .HasForeignKey(v => v.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        // Die übersetzten Namen braucht man überall, wo ein Produkt angezeigt wird. AutoInclude lädt sie immer mit,
        // sonst fehlt irgendwo ein Include und dort steht dann der falsche Name.
        builder.HasMany(p => p.Translations)
            .WithOne()
            .HasForeignKey(t => t.ProductId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Translations).AutoInclude();

        // Gleiches Prinzip bei der Kategorie.
        builder.HasOne<ProductCategory>()
            .WithMany()
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.SetNull);

        // Gleiches Prinzip beim Bild: Fehlt es, bleibt das Produkt.
        builder.HasOne<StoredImage>()
            .WithMany()
            .HasForeignKey(p => p.ImageId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
