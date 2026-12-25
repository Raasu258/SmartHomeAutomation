namespace SmartHomeAutomation.Kitchen.Application.Contracts;

// Was in den Schränken, im Gewürzkarussell und in den Flaschen der 3D-Küche ist. Ändert nie den echten Bestand.
// false = Station unbekannt. ConflictException, wenn sie nichts lagert, etwas nicht hineinpasst oder gerade gekocht wird.
public interface IStorageContentService
{
    // 0 = herausnehmen. isFrozen: Fach der Kühl-Gefrier-Kombi, null = wo es liegt.
    Task<bool> ChangeAsync(Guid stationId, Guid productId, decimal amount, bool? isFrozen = null, CancellationToken ct = default);

    // Übernimmt die Mengen eines echten Lagerorts. Was es nur in der 3D-Küche gibt, bleibt liegen.
    Task<bool> CopyStockAsync(Guid stationId, Guid storageLocationId, CancellationToken ct = default);

    // Für den KitchenRunner: Das Gerät hat diese Menge gerade herausgegeben.
    Task TakeAsync(Guid stationId, Guid productId, decimal amount, CancellationToken ct = default);

    // Ebenso: Der ganze Behälter ist jetzt unterwegs oder wieder in seinem Fach.
    Task MarkContainerAsync(Guid stationId, Guid productId, bool isOut, CancellationToken ct = default);
}
