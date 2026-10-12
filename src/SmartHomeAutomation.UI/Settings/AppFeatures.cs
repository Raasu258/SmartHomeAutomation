using SmartHomeAutomation.Inventory.Contracts.Settings;
using SmartHomeAutomation.UI.Api;

namespace SmartHomeAutomation.UI.Settings;

// Welche Teile der App sichtbar sind. Gespeichert wird auf dem Server, damit alle Geräte gleich aussehen.
// Hier nur zwischengespeichert, damit Navigation und Seiten nicht bei jedem Rendern fragen müssen.
public sealed class AppFeatures(InventorySettingsApi api)
{
    private Task? _loading;

    // Bis die Antwort da ist (oder wenn der Server nicht erreichbar ist): alles anzeigen.
    // Lieber ein Menüpunkt zu viel als ein Lagerort, der beim Speichern unbemerkt verloren geht.
    public bool StorageEnabled { get; private set; } = true;

    // Navigation und Seiten hören hierauf, damit ein Umschalten in den Einstellungen sofort überall greift.
    public event Action? Changed;

    // Mehrere Komponenten rufen das gleichzeitig beim Start: Es gibt trotzdem nur einen Request.
    public Task EnsureLoadedAsync() => _loading ??= LoadAsync();

    public async Task SetStorageEnabledAsync(bool enabled)
    {
        var settings = await api.UpdateAsync(new UpdateInventorySettingsRequest(enabled));
        Apply(settings);
    }

    private async Task LoadAsync()
    {
        try
        {
            Apply(await api.GetAsync());
        }
        catch (ApiException)
        {
            _loading = null;  // beim nächsten Aufruf erneut versuchen, z. B. nach Korrektur der Server-Adresse
        }
    }

    private void Apply(InventorySettingsDto settings)
    {
        if (StorageEnabled == settings.StorageEnabled)
            return;

        StorageEnabled = settings.StorageEnabled;
        Changed?.Invoke();
    }
}
