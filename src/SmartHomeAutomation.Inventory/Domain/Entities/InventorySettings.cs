namespace SmartHomeAutomation.Inventory.Domain.Entities;

// Einstellungen des Inventory-Moduls für die ganze App (alle Geräte), deshalb in der DB und nicht im Browser.
// Genau eine Zeile mit fester Id. Die legt die Migration per Seed an, der Service muss sie nur laden.
internal sealed class InventorySettings
{
    public const int SingletonId = 1;

    public int Id { get; private set; }

    // Lagerorte (und später Bestand) in der App zeigen. Aus = nur Produktkatalog für Rezepte.
    // Reine Anzeige-Einstellung: Die Daten bleiben erhalten und die API nimmt Lagerorte weiter an.
    public bool StorageEnabled { get; private set; }

    private InventorySettings() { }  // für EF Core

    public void Change(bool storageEnabled) => StorageEnabled = storageEnabled;
}
