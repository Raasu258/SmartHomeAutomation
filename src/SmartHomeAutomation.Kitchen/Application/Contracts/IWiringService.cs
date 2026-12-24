using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Kitchen.Application.Contracts;

// Schließt Geräte an eine Steuerung (ESP32) an. Solange gekocht wird, geht das nicht (ConflictException).
public interface IWiringService
{
    // Sucht für jede Leitung des Geräts einen passenden freien Pin. controllerId null = abziehen.
    // false = Gerät unbekannt. ConflictException, wenn die Pins nicht reichen.
    Task<bool> ConnectAsync(Guid stationId, Guid? controllerId, CancellationToken ct = default);

    // Steckt eine Leitung um. false = Gerät unbekannt. ConflictException, wenn der Pin schon belegt ist.
    Task<bool> ChangePinAsync(Guid stationId, Signal signal, int pin, CancellationToken ct = default);
}
