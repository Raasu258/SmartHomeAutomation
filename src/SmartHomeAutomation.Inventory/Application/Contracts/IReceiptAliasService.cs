using SmartHomeAutomation.Inventory.Contracts.Receipts;

namespace SmartHomeAutomation.Inventory.Application.Contracts;

public interface IReceiptAliasService
{
    // Pro Text eine Produkt-Id oder null, in derselben Reihenfolge wie texts. Archivierte Produkte zählen nicht.
    // Zuerst gelernte Zuordnungen des Ladens (nur mit storeId), sonst ein Produkt mit genau diesem Namen.
    Task<IReadOnlyList<Guid?>> MatchAsync(Guid? storeId, IReadOnlyList<string> texts, CancellationToken ct = default);

    Task RememberAsync(RememberReceiptAliasesRequest request, CancellationToken ct = default);
}
