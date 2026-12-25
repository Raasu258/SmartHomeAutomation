using SmartHomeAutomation.Kitchen.Contracts.Runs;

namespace SmartHomeAutomation.Kitchen.Application.Contracts;

// Kocht Jobs auf den Stationen. Es gibt eine Küche, also immer nur einen Job gleichzeitig.
public interface IKitchenRunner
{
    // Der laufende Job, sonst der letzte. null = seit dem Start der Api noch keiner.
    RunDto? Current { get; }
    bool IsActive { get; }
    bool IsCooking(Guid jobId);   // false beim Probelauf, der ändert am Job nichts

    // Startet den Job (reserviert die Zutaten) und kocht ihn im Hintergrund. null = Job unbekannt.
    // ConflictException, wenn schon gekocht wird, Zutaten fehlen oder eine Station nicht bereit ist.
    // isTest = Probelauf: reserviert und bucht nichts, der Job bleibt geplant. Geht nur, wenn alle Geräte simuliert sind.
    Task<RunDto?> StartAsync(Guid jobId, bool isTest = false, CancellationToken ct = default);

    // Zum Zuschauen, ohne Job: ein Rezept, oder null für zwei Beispielrezepte gleichzeitig. Verbraucht nichts, auch nicht den
    // Inhalt der simulierten Schränke. sampleProducts: key → Product.Id, von IProductSeeder. null = Rezept unbekannt.
    Task<RunDto?> StartDemoAsync(Guid? recipeId, IReadOnlyDictionary<string, Guid> sampleProducts, CancellationToken ct = default);

    // Spült alles Schmutzige und räumt es ein. ConflictException, wenn schon alles sauber ist oder gerade gekocht wird.
    Task<RunDto> StartCleaningAsync(CancellationToken ct = default);

    // Antwort des Nutzers, wenn die Küche wartet (WaitingForPerson, Faulted).
    RunDto Decide(RunDecisionRequest request);

    // Not-Aus: alles aus, auch wenn gerade kein Job läuft. Der Job selbst bleibt "Running", denn nur der Nutzer weiß,
    // was verloren ist. Danach auf der Job-Seite abbrechen oder abschließen.
    Task StopAsync(CancellationToken ct = default);
}
