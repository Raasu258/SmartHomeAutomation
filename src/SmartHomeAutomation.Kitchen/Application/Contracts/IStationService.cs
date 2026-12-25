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

    // Stellt die Station an den nächsten freien Platz am Band. null = Station unbekannt.
    // ConflictException, wenn es kein Band gibt, nichts frei ist oder die Station keins braucht.
    Task<StationDto?> DockAsync(Guid id, CancellationToken ct = default);

    // Stellt die Standardküche auf. Steht schon etwas da: replace = true ersetzt alles, sonst ConflictException.
    // productIds: Schlüssel aus products.json → Id.
    Task CreateDefaultAsync(IReadOnlyDictionary<string, Guid> productIds, bool replace = false, CancellationToken ct = default);

    // Refill, Reset oder eine simulierte Störung. false = Station unbekannt. ConflictException, wenn die Aktion hier nicht passt.
    Task<bool> SendAsync(Guid id, StationAction action, CancellationToken ct = default);

    // Bewegt ein einzelnes Bauteil und wartet, bis es wieder in Ruhe ist. null = Station unbekannt. ConflictException, wenn gerade
    // gekocht wird oder das Bauteil sich nicht testen lässt.
    Task<StationTestDto?> TestAsync(Guid id, TestStationRequest request, CancellationToken ct = default);

    // Zeitraffer. ConflictException, sobald ein echtes Gerät in der Küche steht.
    Task ChangeSpeedAsync(int speed, CancellationToken ct = default);
}
