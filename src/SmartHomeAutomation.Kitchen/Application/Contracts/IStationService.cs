using SmartHomeAutomation.Kitchen.Contracts.Runs;
using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Kitchen.Application.Contracts;

// Der Bauplan der Küche. Solange gekocht wird, lässt er sich nicht ändern (ConflictException).
public interface IStationService
{
    Task<KitchenLiveDto> GetLiveAsync(CancellationToken ct = default);
    Task<KitchenLayout> GetLayoutAsync(CancellationToken ct = default);   // für die Stationen, über MQTT

    Task<StationDto> CreateAsync(StationRequest request, CancellationToken ct = default);
    Task<StationDto?> UpdateAsync(Guid id, StationRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);

    Task DeleteAllAsync(CancellationToken ct = default);

    // Legt eine Beispielküche an. ConflictException, wenn schon etwas steht. productIds: Schlüssel aus products.json → Id.
    Task CreateExampleAsync(IReadOnlyDictionary<string, Guid> productIds, CancellationToken ct = default);

    // Refill, Reset oder eine simulierte Störung. false = Station unbekannt. ConflictException, wenn die Aktion hier nicht passt.
    Task<bool> SendAsync(Guid id, StationAction action, CancellationToken ct = default);

    // Zeitraffer. ConflictException, sobald ein echtes Gerät in der Küche steht.
    Task ChangeSpeedAsync(int speed, CancellationToken ct = default);
}
