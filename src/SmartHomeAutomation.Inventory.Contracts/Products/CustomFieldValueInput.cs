namespace SmartHomeAutomation.Inventory.Contracts.Products;

// Value im festen Format: Zahl "1.5", Ja/Nein "true"/"false", Datum "2026-10-14".
public sealed record CustomFieldValueInput(Guid CustomFieldId, string Value);
