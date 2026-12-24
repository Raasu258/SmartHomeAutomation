using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application;

// Eine komplette Küchenzeile zum Ausprobieren. Kann alle Beispielrezepte aus recipes.json ohne Hilfe kochen.
internal static class ExampleKitchen
{
    private const double CounterHeight = 0.9;
    private const double Spacing = 0.4;

    public static IReadOnlyList<Station> Build(IReadOnlyDictionary<string, Guid> productIds)
    {
        // Von links nach rechts, ungefähr in der Reihenfolge, in der sie gebraucht werden: kurze Wege für den Topf.
        Func<double, Station>[] line =
        [
            x => new Station("Wasser", StationKind.Water, OnCounter(x, 0.6), productId: productIds["water"]),
            x => Doser(x, "Milch", "milk", 2000),
            x => Doser(x, "Sahne", "cream", 1000),
            x => Doser(x, "Salz", "salt", 500),
            x => Doser(x, "Nudeln", "pasta", 2000),
            x => Doser(x, "Reis", "rice", 2000),
            x => Doser(x, "Haferflocken", "oats", 1000),
            x => new Station("Herd", StationKind.Hob, OnCounter(x, 0.06)),
            x => new Station("Rührer", StationKind.Mixer, OnCounter(x, 0.6)),
            x => Doser(x, "Tomaten", "tomato_sauce", 2000),
            x => Doser(x, "Öl", "olive_oil", 500),
            x => Doser(x, "Käse", "cheese", 500),
            x => new Station("Ausgabe", StationKind.Serving, OnCounter(x, 0.03)),
        ];

        var width = line.Length * Spacing;
        var left = -width / 2 + Spacing / 2;
        return
        [
            .. line.Select((build, i) => build(Math.Round(left + i * Spacing, 2))),
            new Station("Schiene", StationKind.Transporter, new Placement(0, CounterHeight, 0.24, 0, width, 0.05, 0.06)),
            new Station("Arbeitsplatte", StationKind.Counter, new Placement(0, 0, 0, 0, width, CounterHeight, 0.65)),
            new Station("Kühlschrank", StationKind.Fridge, new Placement(width / 2 + 0.35, 0, 0, 0, 0.6, 1.9, 0.65)),
            new Station("Spüle", StationKind.Sink, new Placement(-width / 2 - 0.45, 0, 0, 0, 0.8, CounterHeight, 0.65)),
            new Station("Rückwand", StationKind.Wall, new Placement(0, 0, -0.4, 0, width + 2, 2.5, 0.1)),
        ];

        Station Doser(double x, string name, string productKey, decimal capacity) =>
            new(name, StationKind.Doser, OnCounter(x, 0.75), productId: productIds[productKey], capacity: capacity);

        static Placement OnCounter(double x, double height) => new(x, CounterHeight, 0, 0, 0.32, height, 0.4);
    }
}
