using SmartHomeAutomation.Inventory.Contracts.Receipts;

namespace SmartHomeAutomation.Inventory.Application.Contracts;

public interface IReceiptService
{
    // Pro Text ein Vorschlag oder null, in derselben Reihenfolge.
    Task<IReadOnlyList<ReceiptMatchDto?>> MatchAsync(Guid? storeId, IReadOnlyList<string> texts, CancellationToken ct = default);

    // Legt fehlende Produkte an, lagert alles ein und merkt sich die Zuordnungen. Alles oder nichts.
    // Rückgabe: Anzahl der eingelagerten Zeilen.
    Task<int> BookAsync(BookReceiptRequest request, CancellationToken ct = default);
}
