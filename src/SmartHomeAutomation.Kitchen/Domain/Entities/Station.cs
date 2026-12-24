using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Domain.Entities;

// Ein Gerät oder Möbelstück der Küche. Alle zusammen sind der Bauplan: Das 3D-Modell zeichnet ihn, der KitchenPlanner
// verteilt danach die Arbeit, und der Simulator baut daraus seine virtuellen Geräte.
internal sealed class Station
{
    public const int MaxNameLength = 100;

    // Grenzen in Metern. Fangen Tippfehler ab, bevor etwas unauffindbar weit draußen steht.
    public const double MaxDistance = 20;
    public const double MinSize = 0.02;
    public const double MaxSize = 10;

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public StationKind Kind { get; private set; }
    public Placement Placement { get; private set; } = null!;
    public bool IsSimulated { get; private set; }

    // Nur Dosierer. ProductId ohne FK, das Produkt liegt im Inventory-Modul.
    public Guid? ProductId { get; private set; }
    public decimal? Capacity { get; private set; }   // in der Einheit des Produkts, null = Festanschluss

    private Station() { }  // für EF Core

    public Station(string name, StationKind kind, Placement placement, bool isSimulated = true, Guid? productId = null, decimal? capacity = null)
    {
        EnumGuard.ThrowIfUndefined(kind);
        Id = Guid.CreateVersion7();
        Kind = kind;
        Change(name, placement, isSimulated, productId, capacity);
    }

    public void Change(string name, Placement placement, bool isSimulated, Guid? productId, decimal? capacity)
    {
        // Erst alles prüfen, dann ändern.
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        name = name.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, MaxNameLength, nameof(name));
        ThrowIfInvalid(placement);

        if (Kind == StationKind.Doser && (productId is null || productId == Guid.Empty))
            throw new ArgumentException($"Dosierer '{name}' braucht ein Produkt.", nameof(productId));
        if (Kind != StationKind.Doser && (productId is not null || capacity is not null))
            throw new ArgumentException("Produkt und Fassungsvermögen gibt es nur beim Dosierer.", nameof(productId));
        if (capacity is { } value)
            Quantity.ThrowIfInvalid(value, nameof(capacity));

        Name = name;
        Placement = placement with { Rotation = (placement.Rotation % 360 + 360) % 360 };   // -90 → 270
        IsSimulated = Kind.IsDevice() && isSimulated;
        ProductId = productId;
        Capacity = capacity;
    }

    private static void ThrowIfInvalid(Placement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        ThrowIfOutside(placement.X, -MaxDistance, MaxDistance, nameof(placement.X));
        ThrowIfOutside(placement.Y, 0, MaxSize, nameof(placement.Y));
        ThrowIfOutside(placement.Z, -MaxDistance, MaxDistance, nameof(placement.Z));
        ThrowIfOutside(placement.Width, MinSize, MaxSize, nameof(placement.Width));
        ThrowIfOutside(placement.Height, MinSize, MaxSize, nameof(placement.Height));
        ThrowIfOutside(placement.Depth, MinSize, MaxSize, nameof(placement.Depth));
    }

    // Als "nicht drin" geschrieben, damit auch NaN durchfällt: Damit ist jeder Vergleich false.
    private static void ThrowIfOutside(double value, double min, double max, string name)
    {
        if (!(value >= min && value <= max))
            throw new ArgumentOutOfRangeException(name, value, $"Muss zwischen {min} und {max} Metern liegen.");
    }
}
