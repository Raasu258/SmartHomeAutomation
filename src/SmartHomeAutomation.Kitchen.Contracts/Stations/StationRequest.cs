namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Zum Anlegen und Ändern, die Felder sind dieselben. Die Art lässt sich nach dem Anlegen nicht mehr ändern.
// Name null: beim Anlegen der übliche Name der Art, beim Ändern bleibt der alte.
// Capacity in der Einheit des Produkts. Drive nur bei Band und Aufzug, null = MotorDrive.Default.
public sealed record StationRequest(
    string? Name,
    StationKind Kind,
    Placement Placement,
    bool IsSimulated = true,
    Guid? ProductId = null,
    decimal? Capacity = null,
    MotorDrive? Drive = null);
