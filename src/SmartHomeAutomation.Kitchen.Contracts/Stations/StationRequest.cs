namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Zum Anlegen und Ändern, die Felder sind dieselben. Die Art lässt sich nach dem Anlegen nicht mehr ändern.
// Capacity in der Einheit des Produkts.
public sealed record StationRequest(
    string Name,
    StationKind Kind,
    Placement Placement,
    bool IsSimulated = true,
    Guid? ProductId = null,
    decimal? Capacity = null);
