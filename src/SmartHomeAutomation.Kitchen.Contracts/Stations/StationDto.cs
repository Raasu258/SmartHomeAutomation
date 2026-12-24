using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// ProductId und Unit gibt es nur bei Dosierer und Wasseranschluss, Capacity nur beim Dosierer,
// Contents nur bei Schränken (StationKinds.IsStorage).
// IsAtBelt: Kommt das Band hierher? null = es gibt keins, oder die Station braucht keins.
// IsSimulated: Den Zustand spielt der Simulator vor. Aus, sobald ein echtes Gerät dahintersteckt.
public sealed record StationDto(
    Guid Id,
    string Name,
    StationKind Kind,
    Placement Placement,
    bool IsSimulated,
    Guid? ProductId,
    string? ProductName,
    MeasuringUnit? Unit,
    decimal? Capacity,
    IReadOnlyList<StoredItemDto> Contents,
    bool? IsAtBelt);
