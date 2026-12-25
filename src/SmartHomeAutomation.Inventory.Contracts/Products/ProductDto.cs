using SmartHomeAutomation.Localization;

namespace SmartHomeAutomation.Inventory.Contracts.Products;

// ImageId: Bild abrufen über GET /api/inventory/images/{imageId}. Null = kein Bild.
// Food ist nur bei Lebensmitteln gesetzt. Flach statt polymorph, damit JSON und Clients einfach bleiben.
// DeletionRequestedAt: zum Löschen vorgemerkt, wird endgültig gelöscht, sobald kein Bestand und in keinem Rezept.
// MinimumStock: So viel (in DefaultUnit) soll immer da sein, sonst landet es auf der Einkaufsliste. Null = egal.
// IsAlwaysAvailable: kommt aus der Leitung. Wird nie reserviert, eingekauft oder als fehlend gemeldet.
// OriginalName: so wurde es angelegt. Translations: Name pro Sprache ("en" → "Milk"), nur wo es einen gibt.
public sealed record ProductDto(
    Guid Id,
    string OriginalName,
    MeasuringUnit DefaultUnit,
    ProductOrigin Origin,
    bool IsArchived,
    DateTime? DeletionRequestedAt,
    DateTime CreatedAt,
    FoodDetailsDto? Food,
    Guid? DefaultStorageLocationId,
    Guid? ImageId,
    Guid? CategoryId,
    IReadOnlyList<CustomFieldValueDto> CustomFieldValues,
    decimal? MinimumStock,
    bool IsAlwaysAvailable,
    IReadOnlyDictionary<string, string>? Translations = null)
{
    // Zum Anzeigen. Wird bei jedem Lesen neu bestimmt: Den laufenden Job sehen vielleicht zwei Leute in zwei Sprachen.
    // Zum Speichern OriginalName nehmen, sonst landet die Sprache des Nutzers in der Datenbank.
    public string Name => Translations?.GetValueOrDefault(Languages.Current) ?? OriginalName;

    // Für die Suche: "Milk" findet auch "Milch", egal welche Sprache gerade eingestellt ist.
    public IEnumerable<string> AllNames() => (Translations?.Values ?? []).Prepend(OriginalName);

    public bool IsCalled(string text) => AllNames().Any(name => name.Contains(text, StringComparison.OrdinalIgnoreCase));
}
