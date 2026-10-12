using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Data.Configurations;

internal sealed class InventorySettingsConfiguration : IEntityTypeConfiguration<InventorySettings>
{
    public void Configure(EntityTypeBuilder<InventorySettings> builder)
    {
        builder.Property(s => s.Id).ValueGeneratedNever();

        // Seed: Die eine Zeile entsteht mit der Migration. Anonymes Objekt, weil die Setter privat sind.
        builder.HasData(new { Id = InventorySettings.SingletonId, StorageEnabled = true });
    }
}
