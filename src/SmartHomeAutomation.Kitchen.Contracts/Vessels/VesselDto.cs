namespace SmartHomeAutomation.Kitchen.Contracts.Vessels;

// Ein Topf oder eine Dose. Number zählt für jede Art ab 1 und steht in echt auf dem Behälter.
// Slot: Fach oder Platz bei der Station. Null = steht dort nur (Topf auf dem Herd, Dose auf dem Band).
// Contents: was seit dem letzten Spülen darin war. UsedAt: wann zuletzt, null = sauber.
public sealed record VesselDto(
    Guid Id, VesselKind Kind, int Number, Guid StationId, int? Slot,
    SoilLevel Soil, IReadOnlyList<string> Contents, DateTime? UsedAt);

public sealed record AddVesselRequest(VesselKind Kind);
