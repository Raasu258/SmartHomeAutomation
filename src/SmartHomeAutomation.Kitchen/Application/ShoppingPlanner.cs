using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application;

// So viel muss man von einem Produkt kaufen. ProductName wird gespeichert, ist also der Originalname.
internal sealed record Shortage(Guid ProductId, string ProductName, decimal Amount, MeasuringUnit Unit);

// Berechnet, was eingekauft werden muss. Ohne DB, damit es sich direkt testen lässt.
internal static class ShoppingPlanner
{
    // Fehlmenge = was geplante Jobs brauchen + Mindestbestand − freier Bestand.
    // Der Mindestbestand kommt obendrauf: Er soll auch nach dem Kochen noch da sein.
    //
    // needs: Bedarf der Jobs, schon mit dem Bestand verglichen (StockComparison).
    // products: alle Produkte. Gelöschte Zutaten, die niemand kaufen kann, fallen dadurch weg.
    public static IReadOnlyList<Shortage> FindShortages(
        IReadOnlyList<IngredientAvailabilityDto> needs,
        IReadOnlyDictionary<Guid, ProductDto> products,
        IReadOnlyDictionary<Guid, decimal> free)
    {
        var needsById = needs.ToDictionary(n => n.ProductId);
        var shortages = new List<Shortage>();

        foreach (var product in products.Values)
        {
            var need = needsById.GetValueOrDefault(product.Id);
            // Archivierte Produkte will man nicht mehr auf Vorrat haben. Für einen geplanten Job braucht man sie trotzdem.
            var minimum = product.IsArchived ? 0 : product.MinimumStock ?? 0;

            // Rezept in g, Produkt inzwischen in Stück: nicht verrechenbar, also die Menge aus dem Rezept.
            var (missing, unit) = need is not null && need.Unit != product.DefaultUnit
                ? (need.Required, need.Unit)
                : ((need?.Required ?? 0) + minimum - free.GetValueOrDefault(product.Id), product.DefaultUnit);

            // In die erlaubten Grenzen bringen: Ein einziges Rezept mit absurder Menge soll nicht die ganze Liste sperren.
            missing = Math.Min(decimal.Round(missing, Quantity.Scale), Quantity.Max);
            if (missing > 0)
                shortages.Add(new Shortage(product.Id, product.OriginalName, missing, unit));
        }

        return shortages;
    }
}
