using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application;

// Eine komplette Küchenzeile zum Ausprobieren. Kann alle Beispielrezepte aus recipes.json ohne Hilfe kochen.
//
//                 [ Vorratsschrank, hängt ]
//   Spüle | Wasser  Salz  Öl  Herd  Rührer  Ausgabe | Gefrierschrank | Kühlschrank
//           ═══════════════ Band ══════════════════════════════════
//
// Dosierer lohnen sich für das, was fast jedes Rezept braucht. Alles andere kommt in Dosen aus den Schränken.
internal static class ExampleKitchen
{
    private const double CounterHeight = 0.9;
    private const double BeltLength = 3;

    public static IReadOnlyList<Station> Build(IReadOnlyDictionary<string, Guid> productIds)
    {
        return
        [
            new Station("Wasser", StationKind.Water, OnCounter(-1.3, 0.6), productId: productIds["water"]),
            Doser(-0.9, "Salz", "salt", 500),
            Doser(-0.5, "Öl", "olive_oil", 500),
            new Station("Herd", StationKind.Hob, OnCounter(-0.1, 0.06)),
            new Station("Rührer", StationKind.Mixer, OnCounter(0.3, 0.6)),
            new Station("Ausgabe", StationKind.Serving, OnCounter(0.7, 0.03)),
            new Station("Band", StationKind.Transporter, new Placement(0, CounterHeight, 0.21, 0, BeltLength, 0.05, 0.2)),

            Storage("Vorratsschrank", StationKind.Cupboard, new Placement(-0.5, 1.7, -0.17, 0, 1.2, 0.65, 0.35),
                ("pasta", 2000), ("rice", 2000), ("oats", 1000), ("couscous", 1000), ("red_lentils", 1000), ("semolina", 500),
                ("sugar", 500), ("tomato_sauce", 2000)),
            Storage("Gefrierschrank", StationKind.Freezer, new Placement(1.2, 0, 0, 0, 0.6, CounterHeight, 0.65), ("frozen_peas", 1500)),
            Storage("Kühlschrank", StationKind.Fridge, new Placement(1.82, 0, 0, 0, 0.6, 1.9, 0.65),
                ("milk", 2000), ("cream", 1000), ("cheese", 500)),

            new Station("Spüle", StationKind.Sink, new Placement(-1.9, 0, 0, 0, 0.8, CounterHeight, 0.65)),
            new Station("Arbeitsplatte", StationKind.Counter, new Placement(-0.3, 0, 0, 0, 2.4, CounterHeight, 0.65)),
            new Station("Rückwand", StationKind.Wall, new Placement(0, 0, -0.4, 0, 5, 2.5, 0.1)),
        ];

        Station Doser(double x, string name, string productKey, decimal capacity) =>
            new(name, StationKind.Doser, OnCounter(x, 0.75), productId: productIds[productKey], capacity: capacity);

        Station Storage(string name, StationKind kind, Placement placement, params (string ProductKey, decimal Amount)[] contents)
        {
            var storage = new Station(name, kind, placement);
            foreach (var (key, amount) in contents)
                storage.Store(productIds[key], amount);
            return storage;
        }

        static Placement OnCounter(double x, double height) => new(x, CounterHeight, -0.1, 0, 0.32, height, 0.4);
    }
}
