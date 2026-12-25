using SmartHomeAutomation.Kitchen.Contracts.Vessels;

namespace SmartHomeAutomation.Kitchen.Application.Contracts;

// Töpfe und Dosen der 3D-Küche. Ändern von Hand geht nicht, solange gekocht wird (ConflictException).
public interface IVesselService
{
    // Stellt einen neuen ins nächste freie Fach. false = Station unbekannt.
    Task<bool> AddAsync(Guid stationId, VesselKind kind, CancellationToken ct = default);

    // false = unbekannt
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);

    // Jemand hat ihn von Hand gespült.
    Task<bool> WashAsync(Guid id, CancellationToken ct = default);
}
