using SmartHomeAutomation.Inventory.Contracts.Receipts;

namespace SmartHomeAutomation.Inventory.Application.Contracts;

public interface IReceiptAliasService
{
    // Pro Text ein Vorschlag oder null, in derselben Reihenfolge wie texts. Archivierte Produkte zählen nicht.
    // Zuerst gelernte Zuordnungen des Ladens (nur mit storeId), dann eine Variante mit genau diesem Namen,
    // zuletzt ein Produkt mit genau diesem Namen (dann ohne Variante).
    Task<IReadOnlyList<ReceiptLineMatchDto?>> MatchAsync(Guid? storeId, IReadOnlyList<string> texts, CancellationToken ct = default);

    Task RememberAsync(RememberReceiptAliasesRequest request, CancellationToken ct = default);

    // "Fehlende anlegen": pro Eintrag Produkt (oder bestehendes mit passendem Namen) und Variante (Name = Bon-Text).
    // Alles in einem SaveChanges: Scheitert ein Eintrag, wird keiner angelegt.
    Task<IReadOnlyList<ReceiptProductResultDto>> CreateProductsAsync(CreateReceiptProductsRequest request, CancellationToken ct = default);
}
