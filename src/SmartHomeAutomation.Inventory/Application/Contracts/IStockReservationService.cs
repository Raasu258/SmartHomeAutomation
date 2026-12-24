using SmartHomeAutomation.Inventory.Contracts.Stock;

namespace SmartHomeAutomation.Inventory.Application.Contracts;

// Bestand für einen laufenden Vorgang zurücklegen. ownerId ist der Vorgang, z. B. die Id eines Jobs.
//
//   ReserveAsync ──► ConsumeAsync   fertig: alles Reservierte abbuchen
//                └─► ReleaseAsync   abgebrochen: nur Verluste abbuchen, der Rest ist wieder frei
//
// Alle drei darf man gefahrlos wiederholen. Das ist nötig, weil Inventory und Kitchen getrennt speichern: Stürzt der
// Server genau dazwischen ab, drückt der Nutzer den Knopf einfach noch einmal, und nichts wird doppelt abgebucht.
public interface IStockReservationService
{
    // Reserviert alles oder nichts (ConflictException, wenn etwas fehlt). Ersetzt frühere Reservierungen des Vorgangs.
    // Schätzmengen (Prise) und immer verfügbare Produkte (Leitungswasser) werden übersprungen. Ist das Lager ausgeschaltet, wird nichts reserviert.
    Task ReserveAsync(Guid ownerId, IReadOnlyList<ProductAmount> needs, CancellationToken ct = default);

    // Was der Vorgang gerade reserviert hat, in der DefaultUnit der Produkte.
    Task<IReadOnlyList<ProductAmount>> GetAsync(Guid ownerId, CancellationToken ct = default);

    // Summe aller Vorgänge pro Produkt, für die Anzeige im Bestand.
    Task<IReadOnlyList<ProductAmount>> GetTotalsAsync(CancellationToken ct = default);

    Task ConsumeAsync(Guid ownerId, CancellationToken ct = default);

    // lost darf pro Produkt höchstens so viel sein, wie reserviert ist.
    Task ReleaseAsync(Guid ownerId, IReadOnlyList<ProductAmount> lost, CancellationToken ct = default);
}
