using SmartHomeAutomation.Inventory.Contracts;

namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// ProductId, Unit und Capacity gibt es nur beim Dosierer. Capacity null = Festanschluss (Wasserleitung), wird nie leer.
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
    decimal? Capacity);
