using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Kitchen.Application.Mappings;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;

namespace SmartHomeAutomation.Kitchen.Application;

// "Was wird gebraucht, und wie viel ist davon frei?" Eine Zeile pro Produkt. Ohne DB, damit Vorrats-Anzeige,
// Einkaufsliste und Resteverwertung dieselbe Rechnung benutzen.
internal static class StockComparison
{
    // free: freier Bestand pro Produkt in dessen DefaultUnit. Fehlt ein Eintrag, ist nichts da.
    // Schätzmengen (Prise) und immer verfügbare Produkte (Leitungswasser) kommen im Ergebnis nicht vor.
    public static IReadOnlyList<IngredientAvailabilityDto> Compare(
        IEnumerable<ProductAmount> needs,
        IReadOnlyDictionary<Guid, ProductDto> products,
        IReadOnlyDictionary<Guid, decimal> free) =>
        needs
            .Where(n => !n.Unit.IsEstimate() && products.GetValueOrDefault(n.ProductId) is not { IsAlwaysAvailable: true })
            .GroupBy(n => n.ProductId)
            .Select(g =>
            {
                // Anzeige in der Einheit des Produkts, darin steht auch der Bestand.
                if (products.TryGetValue(g.Key, out var product) && g.All(n => n.Unit.CanConvertTo(product.DefaultUnit)))
                    return new IngredientAvailabilityDto(
                        g.Key, product.Name, Sum(g, product.DefaultUnit), free.GetValueOrDefault(g.Key), product.DefaultUnit);

                // Produkt gelöscht oder auf eine unpassende Einheit umgestellt (g → Stück): lässt sich nicht vergleichen.
                var first = g.First();
                return new IngredientAvailabilityDto(g.Key, product?.Name ?? RecipeMappings.UnknownProductName, first.Amount, 0, first.Unit);
            })
            .OrderBy(i => i.ProductName)
            .ToList();

    private static decimal Sum(IEnumerable<ProductAmount> amounts, MeasuringUnit unit) =>
        decimal.Round(amounts.Sum(a => MeasuringUnitConversion.TryConvert(a.Amount, a.Unit, unit, out var converted) ? converted : 0), 3);
}
