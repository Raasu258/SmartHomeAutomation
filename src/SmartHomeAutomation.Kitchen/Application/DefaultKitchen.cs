using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application;

// Die Standardküche: eine komplette Küchenzeile als Startpunkt. Kann alle Beispielrezepte aus recipes.json ohne Hilfe kochen.
//
//           A [ Vorratsschrank, hängt ]
//           u
//   Spüle | f | Wasser  Salz  Öl  Herd  Rührer  Ausgabe | Spülmaschine | Kühl-Gefrier-Kombi
//           z   ═══════════════════════ Band ══════════════════════════
//           u [ Topfschrank, unter der Arbeitsplatte ]
//           g
//
// Vier Steuerungen (ESP32) an der Wand. Zusammen sind es 57 Leitungen, ein ESP32 hat 19 brauchbare Pins. Drei wären damit bis
// auf den letzten voll. Mit vier bleibt etwas frei, und stürzt eine ab, steht nur ihre Gruppe.
//
// Dosierer lohnen sich für das, was fast jedes Rezept braucht. Alles andere kommt in Dosen aus den Schränken.
internal static class DefaultKitchen
{
    private const double CounterHeight = 0.9;
    private const double BeltLength = 2.9;
    private const int Boxes = 6;   // so viele, wie in den Spülkorb passen

    public static IReadOnlyList<Station> Build(IReadOnlyDictionary<string, Guid> productIds)
    {
        List<Station> stations =
        [
            new Station("Wasser", StationKind.Water, OnCounter(-1.3, 0.6), productId: productIds["water"]),
            Doser(-0.9, "Salz", "salt", 500),
            Doser(-0.5, "Öl", "olive_oil", 500),
            new Station("Herd", StationKind.Hob, OnCounter(-0.1, 0.06)),
            new Station("Rührer", StationKind.Mixer, OnCounter(0.3, 0.6)),
            new Station("Ausgabe", StationKind.Serving, OnCounter(0.7, 0.03)),
            new Station("Band", StationKind.Transporter, new Placement(-0.05, CounterHeight, 0.21, 0, BeltLength, 0.05, 0.2)),

            new Station("Aufzug", StationKind.Lift, new Placement(-1.67, 0, 0.06, 0, 0.32, 2.35, 0.5)),

            Storage("Vorratsschrank", StationKind.Cupboard, new Placement(-0.9, 1.7, -0.17, 0, 1.2, 0.65, 0.35),
                ("pasta", 2000), ("rice", 2000), ("oats", 1000), ("couscous", 1000), ("red_lentils", 1000), ("semolina", 500),
                ("sugar", 500), ("tomato_sauce", 2000)),
            Storage("Kühlschrank", StationKind.FridgeFreezer, new Placement(1.72, 0, 0, 0, 0.6, 1.9, 0.65),
                ("milk", 2000), ("cream", 1000), ("cheese", 500), ("frozen_peas", 1500)),

            new Station("Topfschrank", StationKind.PotStorage, new Placement(-1.1, 0, 0, 0, 0.8, CounterHeight - 0.04, 0.6)),
            new Station("Spülmaschine", StationKind.Dishwasher, new Placement(1.15, 0, -0.06, 0, 0.48, 1.2, 0.52)),

            new Station("Spüle", StationKind.Sink, new Placement(-2.25, 0, 0, 0, 0.8, CounterHeight, 0.65)),
            new Station("Arbeitsplatte", StationKind.Counter, new Placement(0.1, 0, 0, 0, 1.6, CounterHeight, 0.65)),
            new Station("Platte über dem Topfschrank", StationKind.Counter, new Placement(-1.1, CounterHeight - 0.04, 0, 0, 0.8, 0.04, 0.65)),
            new Station("Rückwand", StationKind.Wall, new Placement(-0.31, 0, -0.4, 0, 4.9, 2.5, 0.1)),
        ];
        stations.Add(Controller("ESP32 Band & Aufzug", -0.05, s => s.Kind.HasDrive()));
        stations.Add(Controller("ESP32 Vorrat", 0.2, s => s.Kind is StationKind.Cupboard or StationKind.PotStorage));
        stations.Add(Controller("ESP32 Kühlen & Spülen", 0.45, s => s.Kind is StationKind.FridgeFreezer or StationKind.Dishwasher));
        stations.Add(Controller("ESP32 Kochen", 0.7, s => s.Kind.Doses() || s.Kind is StationKind.Hob or StationKind.Mixer));

        foreach (var (kind, count) in new[] { (VesselKind.Pot, stations.Single(s => s.Kind == StationKind.PotStorage).CountPlaces(isFrozen: false)!.Value), (VesselKind.Box, Boxes) })
        {
            var homes = stations.Where(s => kind == VesselKind.Pot ? s.Kind == StationKind.PotStorage : s.Kind.IsStorage()).ToList();
            for (var i = 0; i < count; i++)
                homes[i % homes.Count].AddVessel(kind, number: i + 1);
        }
        return stations;

        Station Controller(string name, double x, Func<Station, bool> isMine)
        {
            var controller = new Station(name, StationKind.Controller, new Placement(x, 1.75, -0.325, 0, 0.16, 0.22, 0.05));
            var attached = stations.Where(isMine).ToList();
            foreach (var station in attached)
                station.Connect(controller, attached.SelectMany(s => s.Wires).Select(w => w.Pin));
            return controller;
        }

        Station Doser(double x, string name, string productKey, decimal capacity) =>
            new(name, StationKind.Doser, OnCounter(x, 0.75), productId: productIds[productKey], capacity: capacity);

        Station Storage(string name, StationKind kind, Placement placement, params (string ProductKey, decimal Amount)[] contents)
        {
            var storage = new Station(name, kind, placement);
            foreach (var (key, amount) in contents)
                storage.Store(productIds[key], amount, isFrozen: key.StartsWith("frozen"));
            return storage;
        }

        static Placement OnCounter(double x, double height) => new(x, CounterHeight, -0.1, 0, 0.32, height, 0.4);
    }
}
