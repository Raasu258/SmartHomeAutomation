using SmartHomeAutomation.Kitchen.Contracts.Runs;

namespace SmartHomeAutomation.Kitchen.Application.Contracts;

// Kocht Jobs auf den Stationen. Es gibt eine Küche und einen Topf, also immer nur einen Job gleichzeitig.
public interface IKitchenRunner
{
    // Der laufende Job, sonst der letzte. null = seit dem Start der Api noch keiner.
    RunDto? Current { get; }
    bool IsActive { get; }
    bool IsCooking(Guid jobId);

    // Startet den Job (reserviert die Zutaten) und kocht ihn im Hintergrund. null = Job unbekannt.
    // ConflictException, wenn schon gekocht wird, Zutaten fehlen oder eine Station nicht bereit ist.
    Task<RunDto?> StartAsync(Guid jobId, CancellationToken ct = default);

    // Antwort des Nutzers, wenn die Küche wartet (WaitingForPerson, Faulted).
    RunDto Decide(RunDecisionRequest request);

    // Not-Aus: alles aus, auch wenn gerade kein Job läuft. Der Job selbst bleibt "Running", denn nur der Nutzer weiß,
    // was verloren ist. Danach auf der Job-Seite abbrechen oder abschließen.
    Task StopAsync(CancellationToken ct = default);
}
