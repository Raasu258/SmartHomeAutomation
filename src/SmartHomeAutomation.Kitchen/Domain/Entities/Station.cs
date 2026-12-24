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

    // Dosierer und Wasseranschluss. Ohne FK, das Produkt liegt im Inventory-Modul.
    public Guid? ProductId { get; private set; }
    public decimal? Capacity { get; private set; }   // nur Dosierer, in der Einheit des Produkts

    public BeltDrive? Drive { get; private set; }    // nur Band

    // Nur Schränke. Reicht zum Ausprobieren, mit dem echten Bestand hat das nichts zu tun.
    private readonly List<StoredItem> _contents = [];
    public IReadOnlyCollection<StoredItem> Contents => _contents;

    private Station() { }  // für EF Core

    public Station(string name, StationKind kind, Placement placement, bool isSimulated = true, Guid? productId = null, decimal? capacity = null,
        BeltDrive? drive = null)
    {
        EnumGuard.ThrowIfUndefined(kind);
        Id = Guid.CreateVersion7();
        Kind = kind;
        Change(name, placement, isSimulated, productId, capacity, drive);
    }

    public void Change(string name, Placement placement, bool isSimulated, Guid? productId, decimal? capacity, BeltDrive? drive = null)
    {
        // Erst alles prüfen, dann ändern.
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        name = name.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, MaxNameLength, nameof(name));
        ThrowIfInvalid(placement);

        if (Kind.Doses() && (productId is null || productId == Guid.Empty))
            throw new ArgumentException(T($"'{name}' braucht ein Produkt."), nameof(productId));
        if (!Kind.Doses() && productId is not null)
            throw new ArgumentException(T("Ein festes Produkt haben nur Dosierer und Wasseranschluss."), nameof(productId));
        if (Kind == StationKind.Doser && capacity is null)
            throw new ArgumentException(T($"Dosierer '{name}' braucht ein Fassungsvermögen."), nameof(capacity));
        if (Kind != StationKind.Doser && capacity is not null)
            throw new ArgumentException(T("Ein Fassungsvermögen hat nur der Dosierer."), nameof(capacity));
        if (capacity is { } value)
            Quantity.ThrowIfInvalid(value, nameof(capacity));
        if (Kind != StationKind.Transporter && drive is not null)
            throw new ArgumentException(T("Einen Bandmotor hat nur das Band."), nameof(drive));
        if (drive is not null && !(drive is { Torque: >= 0.05 and <= 100, MaxSpeed: >= 0.02 and <= 1 }))
            throw new ArgumentException(T("Der Motor braucht 0,05 bis 100 Nm und 0,02 bis 1 m/s."), nameof(drive));

        Name = name;
        Placement = placement with { Rotation = (placement.Rotation % 360 + 360) % 360 };   // -90 → 270
        IsSimulated = Kind.IsDevice() && isSimulated;
        ProductId = productId;
        Capacity = capacity;
        Drive = Kind == StationKind.Transporter ? drive ?? Drive ?? BeltDrive.Default : null;
    }

    public decimal AmountOf(Guid productId) => _contents.FirstOrDefault(i => i.ProductId == productId)?.Amount ?? 0;

    public bool IsFrozen(Guid productId) => _contents.Any(i => i.ProductId == productId && i.IsFrozen);

    // Ab jetzt liegt so viel davon hier. 0 = nichts mehr. isFrozen wählt bei der Kombi das Fach, null = dort lassen, wo es liegt.
    public void Store(Guid productId, decimal amount, bool? isFrozen = null)
    {
        if (!Kind.IsStorage())
            throw new InvalidOperationException($"{Kind} ist kein Schrank.");
        if (amount != 0)
            Quantity.ThrowIfInvalid(amount, nameof(amount));

        var item = _contents.FirstOrDefault(i => i.ProductId == productId);
        if (amount == 0)
        {
            _contents.RemoveAll(i => i.ProductId == productId);
            return;
        }
        if (item is null)
            _contents.Add(item = new StoredItem(Id, productId));
        item.Amount = amount;
        item.IsFrozen = Kind switch
        {
            StationKind.Freezer => true,
            StationKind.FridgeFreezer => isFrozen ?? item.IsFrozen,
            _ => false
        };
    }

    public void MoveTo(Placement placement)
    {
        ThrowIfInvalid(placement);
        Placement = placement;
    }

    private static void ThrowIfInvalid(Placement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        ThrowIfOutside(placement.X, -MaxDistance, MaxDistance, T("Rechts"));
        ThrowIfOutside(placement.Y, 0, MaxSize, T("Höhe über dem Boden"));
        ThrowIfOutside(placement.Z, -MaxDistance, MaxDistance, T("Vorne"));
        ThrowIfOutside(placement.Width, MinSize, MaxSize, T("Breite"));
        ThrowIfOutside(placement.Height, MinSize, MaxSize, T("Höhe"));
        ThrowIfOutside(placement.Depth, MinSize, MaxSize, T("Tiefe"));
    }

    // Als "nicht drin" geschrieben, damit auch NaN durchfällt: Damit ist jeder Vergleich false.
    private static void ThrowIfOutside(double value, double min, double max, string label)
    {
        if (!(value >= min && value <= max))
            throw new ArgumentOutOfRangeException(paramName: null, T($"{label} muss zwischen {min} und {max} Metern liegen."));
    }
}
