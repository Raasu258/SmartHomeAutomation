using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application;

// Die Standardküche: eine komplette Küchenzeile als Startpunkt. Kann alle Beispielrezepte aus recipes.json ohne Hilfe kochen.
//
//           A [ Vorratsschrank, hängt ]
//           u
//                               Auslauf
//   Spüle | f | Ausgabe  Herd  Karussell  Herd  Rührer  Ausgabe | Spülmaschine | Kühl-Gefrier-Kombi
//           z   ═══════════════════════ Band ══════════════════════════
//           u [ Topfschrank, unter der Arbeitsplatte ]
//           g
//
// Sechs Steuerungen (ESP32) an der Wand. Zusammen sind es 93 Leitungen, ein ESP32 hat 19 brauchbare Pins. Stürzt eine ab,
// steht nur ihre Gruppe.
//
// Zwei Herde: Es kochen zwei Töpfe gleichzeitig. Karussell und Auslauf stehen dazwischen und erreichen beide (SwingArm),
// so können die Töpfe zum Würzen stehen bleiben. Alles andere kommt aus den Schränken, und ein
// Greifer darüber kippt es langsam hinein.
internal static class DefaultKitchen
{
    private const double CounterHeight = 0.9;
    private const double BeltLength = 2.9;
    private const double Level = 0.05;   // so hoch sind Band, Herde und Ausgaben: Der Schieber kann einen Topf nur auf einer Ebene bewegen
    private const int Pots = 6;
    private const int Boxes = 6;   // so viele, wie in den Spülkorb passen

    public static IReadOnlyList<Station> Build(IReadOnlyDictionary<string, Guid> productIds)
    {
        List<Station> stations =
        [
            // Hintereinander: vorne das Karussell, dahinter Rohr und Flaschen. Beide reichen über beide Herde.
            Filled(Mark("Gewürzkarussell"), StationKind.SpiceRack, new Placement(-0.5, CounterHeight, -0.04, 0, 0.3, 0.42, 0.26), null,
                ("salt", 500), ("pepper", 100), ("paprika", 100), ("sugar", 500)),
            Filled(Mark("Auslauf"), StationKind.Spout, new Placement(-0.5, CounterHeight, -0.24, 0, 0.3, 0.6, 0.12), productIds["water"],
                ("olive_oil", 750), ("vinegar", 750)),
            new Station(Mark("Herd links"), StationKind.Hob, OnCounter(-0.9, Level)),
            new Station(Mark("Herd rechts"), StationKind.Hob, OnCounter(-0.1, Level)),
            new Station(Mark("Rührer"), StationKind.Mixer, OnCounter(0.3, 0.6)),
            new Station(Mark("Ausgabe 1"), StationKind.Serving, OnCounter(-1.3, Level)),
            new Station(Mark("Ausgabe 2"), StationKind.Serving, OnCounter(0.7, Level)),
            // Unter dem Hängeschrank, vom linken bis zum rechten Herd.
            new Station(Mark("Greifer"), StationKind.Gripper, new Placement(-0.5, 1.56, 0.05, 0, 1.3, 0.1, 0.5)),
            new Station(Mark("Band"), StationKind.Transporter, new Placement(-0.05, CounterHeight, 0.21, 0, BeltLength, Level, 0.2)),

            new Station(Mark("Aufzug"), StationKind.Lift, new Placement(-1.67, 0, 0.06, 0, 0.32, 2.35, 0.5)),

            Filled(Mark("Vorratsschrank"), StationKind.Cupboard, new Placement(-0.9, 1.7, -0.17, 0, 1.2, 0.65, 0.35), null,
                ("pasta", 2000), ("rice", 2000), ("oats", 1000), ("couscous", 1000), ("red_lentils", 1000), ("semolina", 500),
                ("tomato_sauce", 2000)),
            Filled(Mark("Kühlschrank"), StationKind.FridgeFreezer, new Placement(1.72, 0, 0, 0, 0.6, 1.9, 0.65), null,
                ("milk", 2000), ("cream", 1000), ("cheese", 500), ("frozen_peas", 1500)),

            new Station(Mark("Topfschrank"), StationKind.PotStorage, new Placement(-1.1, 0, 0, 0, 0.8, CounterHeight - 0.04, 0.6)),
            new Station(Mark("Spülmaschine"), StationKind.Dishwasher, new Placement(1.15, 0, -0.115, 0, 0.48, 1.4, 0.46)),

            new Station(Mark("Spüle"), StationKind.Sink, new Placement(-2.25, 0, 0, 0, 0.8, CounterHeight, 0.65)),
            new Station(Mark("Arbeitsplatte"), StationKind.Counter, new Placement(0.1, 0, 0, 0, 1.6, CounterHeight, 0.65)),
            new Station(Mark("Platte über dem Topfschrank"), StationKind.Counter, new Placement(-1.1, CounterHeight - 0.04, 0, 0, 0.8, 0.04, 0.65)),
            new Station(Mark("Rückwand"), StationKind.Wall, new Placement(-0.31, 0, -0.4, 0, 4.9, 2.5, 0.1)),
        ];
        stations.Add(Controller(Mark("ESP32 Band & Aufzug"), -0.05, s => s.Kind.HasDrive()));
        stations.Add(Controller(Mark("ESP32 Vorrat"), 0.2, s => s.Kind is StationKind.Cupboard));
        stations.Add(Controller(Mark("ESP32 Kühlen"), 0.45, s => s.Kind is StationKind.FridgeFreezer));
        stations.Add(Controller(Mark("ESP32 Geschirr"), 0.7, s => s.Kind is StationKind.PotStorage or StationKind.Dishwasher));
        stations.Add(Controller(Mark("ESP32 Kochen"), 0.95, s => s.Kind.HasArm() || s.Kind is StationKind.Hob or StationKind.Mixer));

        stations.Add(Controller(Mark("ESP32 Greifer"), 1.2, s => s.Kind is StationKind.Gripper));

        foreach (var (kind, count) in new[] { (VesselKind.Pot, Pots), (VesselKind.Box, Boxes) })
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

        Station Filled(string name, StationKind kind, Placement placement, Guid? productId, params (string ProductKey, decimal Amount)[] contents)
        {
            var station = new Station(name, kind, placement, productId: productId);
            foreach (var (key, amount) in contents)
                station.Store(productIds[key], amount, isFrozen: key.StartsWith("frozen"));
            return station;
        }

        static Placement OnCounter(double x, double height) => new(x, CounterHeight, -0.1, 0, 0.32, height, 0.4);
    }
}
