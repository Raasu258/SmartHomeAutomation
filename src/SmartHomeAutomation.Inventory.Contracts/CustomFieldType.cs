namespace SmartHomeAutomation.Inventory.Contracts;

// Welche Art Wert ein eigenes Feld aufnimmt. Die Felder selbst legt der Nutzer an (Tabelle),
// die möglichen Typen sind fest im Code (Enum), weil UI und Prüfung jeden Typ kennen müssen.
public enum CustomFieldType
{
    Text,
    Number,
    YesNo,
    Date
}
