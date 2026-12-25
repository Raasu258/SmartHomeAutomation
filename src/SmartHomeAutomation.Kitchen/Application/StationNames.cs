using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application;

// Gespeichert wird immer der deutsche Name. Kennt en.json ihn, liest ihn jeder in seiner Sprache (Station.DisplayName),
// genau wie die Texte der App. Einen selbst ausgedachten Namen kennt sie nicht, der bleibt, wie er ist.
internal static class StationNames
{
    // So heißt eine neue Station, bis ihr jemand einen eigenen Namen gibt.
    public static string DefaultFor(StationKind kind) => kind switch
    {
        StationKind.Doser => Mark("Dosierer"),
        StationKind.Water => Mark("Wasseranschluss"),
        StationKind.SpiceRack => Mark("Gewürzkarussell"),
        StationKind.Spout => Mark("Auslauf am Herd"),
        StationKind.Drain => Mark("Abgießer"),
        StationKind.Hob => Mark("Herd"),
        StationKind.Mixer => Mark("Rührer"),
        StationKind.Gripper => Mark("Greifer"),
        StationKind.Transporter => Mark("Band"),
        StationKind.Lift => Mark("Aufzug"),
        StationKind.Cupboard => Mark("Schrank"),
        StationKind.Fridge => Mark("Kühlschrank"),
        StationKind.Freezer => Mark("Gefrierschrank"),
        StationKind.FridgeFreezer => Mark("Kühl-Gefrier-Kombi"),
        StationKind.PotStorage => Mark("Topfschrank"),
        StationKind.Dishwasher => Mark("Spülmaschine"),
        StationKind.Controller => Mark("Steuerung (ESP32)"),
        StationKind.Serving => Mark("Ausgabe"),
        StationKind.Counter => Mark("Arbeitsplatte"),
        StationKind.Sink => Mark("Spüle"),
        StationKind.Wall => Mark("Wand"),
        _ => kind.ToString()
    };

    // Ein Dosierer heißt oft wie sein Produkt. Dessen Übersetzung steht beim Produkt.
    public static string NameOf(this Station station, IReadOnlyDictionary<Guid, ProductDto> products) =>
        station.ProductId is { } id && products.GetValueOrDefault(id) is { } product && product.OriginalName == station.Name
            ? product.Name
            : station.DisplayName;
}
