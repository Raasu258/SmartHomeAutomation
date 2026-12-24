using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Domain.Entities;

// Eine Charge im Vorrat: "1,5 kg Mehl im Vorratsschrank, MHD 03/2027". Mehrere Chargen pro Produkt sind normal
// (alte und neue Milch mit verschiedenem MHD), deshalb erhöht Einlagern keine Zahl, sondern legt eine neue Charge an.
// Die Menge ist immer in der DefaultUnit des Produkts. Die Einheit steht deshalb nicht hier, sondern am Produkt.
internal sealed class StockEntry
{
    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid StorageLocationId { get; private set; }
    public decimal Amount { get; private set; }

    // Mindesthaltbarkeitsdatum. Optional: Salz, Spülmittel und Batterien haben keins.
    public DateOnly? BestBefore { get; private set; }

    // Wann eingelagert wurde. Bei gleichem MHD wird die ältere Charge zuerst verbraucht.
    public DateTime StockedAt { get; private set; }

    // Leere Chargen bleiben nicht stehen, der StockService löscht sie nach dem Verbrauchen.
    public bool IsEmpty => Amount == 0;

    private StockEntry() { }  // für EF Core

    // Ob Produkt und Lagerort existieren und die Menge schon umgerechnet ist, prüft der StockService.
    public StockEntry(Guid productId, Guid storageLocationId, decimal amount, DateOnly? bestBefore)
    {
        if (productId == Guid.Empty)
            throw new ArgumentException(T("ProductId darf nicht leer sein."), nameof(productId));
        if (storageLocationId == Guid.Empty)
            throw new ArgumentException(T("Lagerort-Id darf nicht leer sein."), nameof(storageLocationId));
        Quantity.ThrowIfInvalid(amount);

        Id = Guid.CreateVersion7();
        ProductId = productId;
        StorageLocationId = storageLocationId;
        Amount = amount;
        BestBefore = bestBefore;
        StockedAt = DateTime.UtcNow;
    }

    // Ob der neue Lagerort existiert, prüft der StockService.
    public void Move(Guid storageLocationId)
    {
        if (storageLocationId == Guid.Empty)
            throw new ArgumentException(T("Lagerort-Id darf nicht leer sein."), nameof(storageLocationId));
        StorageLocationId = storageLocationId;
    }

    // Zieht höchstens den vorhandenen Bestand ab und gibt zurück, wie viel tatsächlich abgezogen wurde.
    // Den Rest nimmt StockConsumption von der nächsten Charge. Die Menge ist schon in der DefaultUnit.
    public decimal Consume(decimal amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);

        var taken = Math.Min(amount, Amount);
        Amount -= taken;
        return taken;
    }

    // Aus genau dieser Charge etwas wegwerfen. Mehr als da ist, geht nicht: Das wäre ein Tippfehler.
    public void Discard(decimal amount)
    {
        Quantity.ThrowIfInvalid(amount);
        if (amount > Amount)
            throw new ConflictException(T($"In dieser Charge sind nur {Amount:0.###}, {amount:0.###} lassen sich nicht entsorgen."));
        Amount -= amount;
    }

    // Nachgezählt: So viel ist wirklich da. Für "nichts mehr da" gibt es Entsorgen.
    public void Correct(decimal amount, DateOnly? bestBefore)
    {
        Quantity.ThrowIfInvalid(amount);
        Amount = amount;
        BestBefore = bestBefore;
    }

    // Ändert sich die DefaultUnit des Produkts, wandert die Menge mit: 1500 g → 1,5 kg.
    // Anders als die Packungsgröße am Barcode darf Bestand dabei nicht verschwinden. Geht die Umrechnung nicht,
    // fliegt eine Exception. Der ProductCatalog prüft das vorher und lehnt die Einheitenänderung dann ganz ab.
    public void ConvertAmount(MeasuringUnit from, MeasuringUnit to)
    {
        if (from == to)
            return;

        if (!MeasuringUnitConversion.TryConvert(Amount, from, to, out var converted))
            throw new ArgumentException(T($"Bestand in {from} lässt sich nicht in {to} umrechnen."), nameof(to));

        // 1 g → 0,001 kg passt noch, 0,5 g → 0,0005 kg nicht mehr (3 Nachkommastellen). Dann lieber Fehler als still 0.
        Quantity.ThrowIfInvalid(converted, nameof(Amount));
        Amount = converted;
    }
}
