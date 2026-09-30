namespace SmartHomeAutomation.Inventory.Contracts;

// Wie etwas gelagert wird. Feste, kleine Menge → Enum statt eigener Tabelle.
// Später nutzbar für Automationen (z. B. MHD verlängern beim Einfrieren).
public enum StorageKind
{
    Ambient,
    Fridge,
    Freezer
}
