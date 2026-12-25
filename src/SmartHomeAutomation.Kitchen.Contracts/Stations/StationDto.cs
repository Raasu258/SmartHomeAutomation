using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Name: in der Sprache des Nutzers. OriginalName: so, wie er gespeichert ist. Den braucht man zum Zurückschicken.
// ProductId und Unit gibt es nur, wo ein Produkt fest eingestellt ist (StationKinds.Doses), Capacity nur beim Dosierer,
// Contents nur bei Schränken, Gewürzkarussell und Auslauf (StationKinds.HasContents).
// Drive und MaxLoadKg (was der Motor höchstens bewegt) gibt es nur bei Band und Aufzug.
// Shelf: die Fächer im Schrank, FreezerShelf die im Gefrierteil der Kombi.
// Places: wie viele Plätze es insgesamt gibt, auch in Gewürzkarussell und Auslauf. Ohne den Gefrierteil der Kombi.
// ControllerId null = nicht angeschlossen, das Gerät hat dann seine eigene Steuerung.
// Access: Wie kommt das Band hierher? null = es gibt keins, oder die Station braucht keins.
// ReachesHob: Kommt der Arm oder Greifer über einen Herd? null = hat keinen.
// TestableParts: was sich einzeln ausprobieren lässt.
// IsSimulated: Den Zustand spielt der Simulator vor. Aus, sobald ein echtes Gerät dahintersteckt.
public sealed record StationDto(
    Guid Id,
    string Name,
    string OriginalName,
    StationKind Kind,
    Placement Placement,
    bool IsSimulated,
    Guid? ProductId,
    string? ProductName,
    MeasuringUnit? Unit,
    decimal? Capacity,
    IReadOnlyList<StoredItemDto> Contents,
    BeltAccess? Access,
    MotorDrive? Drive,
    double? MaxLoadKg,
    Guid? ControllerId,
    IReadOnlyList<WireDto> Wires,
    int? Places,
    ShelfGrid? Shelf,
    ShelfGrid? FreezerShelf,
    bool? ReachesHob,
    IReadOnlyList<Signal> TestableParts);
