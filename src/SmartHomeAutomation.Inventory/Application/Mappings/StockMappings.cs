using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Application.Mappings;

internal static class StockMappings
{
    // Die Einheit steht am Produkt, nicht an der Charge. Deshalb muss der Aufrufer sie mitgeben.
    public static StockEntryDto ToDto(this StockEntry entry, MeasuringUnit unit) => new(
        entry.Id,
        entry.ProductId,
        entry.StorageLocationId,
        entry.Amount,
        unit,
        entry.BestBefore,
        entry.StockedAt);
}
