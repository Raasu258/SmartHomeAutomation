using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;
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
    public string DisplayName => T(Name);   // in der Sprache des Nutzers, siehe StationNames
    public StationKind Kind { get; private set; }
    public Placement Placement { get; private set; } = null!;
    public bool IsSimulated { get; private set; }

    // Was fest eingestellt ist: beim Dosierer sein Produkt, bei Wasseranschluss und Auslauf das Wasser. Ohne FK, das Produkt
    // liegt im Inventory-Modul.
    public Guid? ProductId { get; private set; }
    public decimal? Capacity { get; private set; }   // nur Dosierer, in der Einheit des Produkts

    public MotorDrive? Drive { get; private set; }    // nur Band und Aufzug

    // Was der Motor höchstens bewegt, in kg
    public double? MaxLoadKg => Kind == StationKind.Lift ? Drive?.MaxLoad(MotorLoad.InLift) : Drive?.MaxLoad(kg => MotorLoad.OnBelt(kg, Placement.Width));

    // Schränke, Gewürzkarussell und Flaschen am Auslauf. Reicht zum Ausprobieren, mit dem echten Bestand hat das nichts zu tun.
    private readonly List<StoredItem> _contents = [];
    public IReadOnlyCollection<StoredItem> Contents => _contents;

    // Töpfe und Dosen, die gerade hier sind.
    private readonly List<Vessel> _vessels = [];
    public IReadOnlyCollection<Vessel> Vessels => _vessels;

    // Leitungen zu einer Steuerung. Entweder alle oder keine: Ein halb angeschlossenes Gerät gibt es nicht.
    private readonly List<Wire> _wires = [];
    public IReadOnlyCollection<Wire> Wires => _wires;
    public Guid? ControllerId => _wires.FirstOrDefault()?.ControllerId;

    private Station() { }  // für EF Core

    public Station(string name, StationKind kind, Placement placement, bool isSimulated = true, Guid? productId = null, decimal? capacity = null,
        MotorDrive? drive = null)
    {
        EnumGuard.ThrowIfUndefined(kind);
        Id = Guid.CreateVersion7();
        Kind = kind;
        Change(name, placement, isSimulated, productId, capacity, drive);
    }

    public void Change(string name, Placement placement, bool isSimulated, Guid? productId, decimal? capacity, MotorDrive? drive = null)
    {
        // Erst alles prüfen, dann ändern.
        if (ControllerId is not null && isSimulated != IsSimulated)
            throw new ConflictException(T($"'{DisplayName}' hängt an einer Steuerung. Dort umstellen, ob sie simuliert ist."));
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        name = name.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, MaxNameLength, nameof(name));
        ThrowIfInvalid(placement);

        if (Kind.Doses() && (productId is null || productId == Guid.Empty))
            throw new ArgumentException(T($"'{name}' braucht ein Produkt."), nameof(productId));
        if (!Kind.Doses() && productId is not null)
            throw new ArgumentException(T("Ein festes Produkt haben nur Dosierer, Wasseranschluss und Auslauf."), nameof(productId));
        if (Kind == StationKind.Doser && capacity is null)
            throw new ArgumentException(T($"Dosierer '{name}' braucht ein Fassungsvermögen."), nameof(capacity));
        if (Kind != StationKind.Doser && capacity is not null)
            throw new ArgumentException(T("Ein Fassungsvermögen hat nur der Dosierer."), nameof(capacity));
        if (capacity is { } value)
            Quantity.ThrowIfInvalid(value, nameof(capacity));
        if (!Kind.HasDrive() && drive is not null)
            throw new ArgumentException(T("Einen Motor zum Einstellen haben nur Band und Aufzug."), nameof(drive));
        if (drive is not null && !(drive is { Torque: >= 0.05 and <= 100, MaxSpeed: >= 0.02 and <= 1 }))
            throw new ArgumentException(T("Der Motor braucht 0,05 bis 100 Nm und 0,02 bis 1 m/s."), nameof(drive));

        Name = name;
        Placement = placement with { Rotation = (placement.Rotation % 360 + 360) % 360 };   // -90 → 270
        IsSimulated = Kind.IsDevice() && isSimulated;
        ProductId = productId;
        Capacity = capacity;
        Drive = Kind.HasDrive() ? drive ?? Drive ?? MotorDrive.Default : null;
    }

    public decimal AmountOf(Guid productId) => _contents.FirstOrDefault(i => i.ProductId == productId)?.Amount ?? 0;

    public bool IsFrozen(Guid productId) => _contents.Any(i => i.ProductId == productId && i.IsFrozen);

    // Ab jetzt liegt so viel davon hier. 0 = nichts mehr. isFrozen wählt bei der Kombi das Fach, null = dort lassen, wo es liegt.
    public void Store(Guid productId, decimal amount, bool? isFrozen = null)
    {
        if (!Kind.HasContents())
            throw new InvalidOperationException($"{Kind} hat keine Fächer.");
        if (amount != 0)
            Quantity.ThrowIfInvalid(amount, nameof(amount));

        var item = _contents.FirstOrDefault(i => i.ProductId == productId);
        if (amount == 0)
        {
            _contents.RemoveAll(i => i.ProductId == productId);
            return;
        }
        var frozen = Kind switch
        {
            StationKind.Freezer => true,
            StationKind.FridgeFreezer => isFrozen ?? item?.IsFrozen ?? false,
            _ => false
        };
        // Wer schon ein Fach hat, behält es. Sonst müsste man in echt umräumen.
        var slot = item is not null && item.IsFrozen == frozen ? item.Slot : FindFreeSlot(frozen);

        if (item is null)
            _contents.Add(item = new StoredItem(Id, productId));
        (item.Amount, item.IsFrozen, item.Slot) = (amount, frozen, slot);
    }

    // Ist inzwischen nichts mehr davon da, gibt es auch nichts zu merken.
    public void MarkContainer(Guid productId, bool isOut)
    {
        if (_contents.FirstOrDefault(i => i.ProductId == productId) is { } item)
            item.IsOut = isOut;
    }

    public int? SlotOf(Guid productId) => _contents.FirstOrDefault(i => i.ProductId == productId)?.Slot;

    // null = hat keine Fächer. isFrozen zählt nur bei der Kombi.
    public ShelfGrid? FindShelf(bool isFrozen) => ShelfGrid.Of(Kind, Placement.Width, Placement.Height, isFrozen);

    // So viele Plätze gibt es. Wurde der Schrank nachträglich verkleinert, zählt der höchste belegte.
    public int? CountPlaces(bool isFrozen)
    {
        int? count = Kind switch
        {
            StationKind.SpiceRack => Carousel.SpicePlaces,
            StationKind.Spout => Carousel.Bottles,
            _ => FindShelf(isFrozen)?.Places
        };
        if (count is not { } places)
            return null;
        return UsedSlots(Kind == StationKind.FridgeFreezer ? isFrozen : IsAllFrozen).Append(places).Max();
    }

    // Freie Fächer für Dosen oder Töpfe. alsoUsed: was außerdem belegt ist oder bis dahin belegt sein wird (siehe DishPlan).
    public IEnumerable<int> FreeSlots(IEnumerable<int> alsoUsed) =>
        Enumerable.Range(1, CountPlaces(IsAllFrozen) ?? 0).Except(_contents.Where(i => i.IsFrozen == IsAllFrozen).Select(i => i.Slot)).Except(alsoUsed);

    // number: welche Nummer auf dem Behälter steht. Muss in der ganzen Küche eindeutig sein, das weiß nur der Aufrufer.
    public Vessel AddVessel(VesselKind kind, int number)
    {
        if (kind == VesselKind.Pot ? Kind != StationKind.PotStorage : !Kind.IsStorage())
            throw new ConflictException(T($"In '{DisplayName}' gehört so etwas nicht."));
        var vessel = new Vessel(kind, number, Id, FindFreeSlot(IsAllFrozen));
        _vessels.Add(vessel);
        return vessel;
    }

    private bool IsAllFrozen => Kind == StationKind.Freezer;

    // Dosen stehen bei der Kombi im Kühlteil, im Gefrierfach wäre nur unnötig Platz weg.
    private IEnumerable<int> UsedSlots(bool isFrozen) =>
        _contents.Where(i => i.IsFrozen == isFrozen).Select(i => i.Slot)
            .Concat(isFrozen == IsAllFrozen ? _vessels.Select(v => v.Slot).OfType<int>() : []);

    private int FindFreeSlot(bool isFrozen)
    {
        var used = UsedSlots(isFrozen).ToHashSet();
        var slot = Enumerable.Range(1, CountPlaces(isFrozen)!.Value).FirstOrDefault(s => !used.Contains(s));
        return slot > 0 ? slot : throw new ConflictException(T($"In '{DisplayName}' ist kein Fach mehr frei."));
    }

    // usedPins: was an dieser Steuerung schon belegt ist. Ab jetzt gilt für das Gerät auch, ob die Steuerung echt ist.
    public void Connect(Station controller, IEnumerable<int> usedPins)
    {
        if (controller.Kind != StationKind.Controller)
            throw new ArgumentException(T($"'{controller.DisplayName}' ist keine Steuerung."), nameof(controller));
        var signals = Wiring.SignalsOf(Kind);
        if (signals.Count == 0)
            throw new ConflictException(T($"'{DisplayName}' lässt sich nicht an eine Steuerung anschließen."));
        if (ControllerId == controller.Id)
            return;

        // Erst für alles einen Pin suchen, dann stecken. Analog zuerst, dafür taugen die wenigsten.
        var used = usedPins.ToHashSet();
        var pins = new Dictionary<Signal, int>();
        foreach (var signal in signals.OrderByDescending(Wiring.ModeOf))
        {
            var free = Esp32.PinsFor(Wiring.ModeOf(signal)).Where(p => !used.Contains(p)).ToList();
            if (free.Count == 0)
                throw new ConflictException(T($"An '{controller.DisplayName}' sind nicht genug passende Pins frei für '{DisplayName}'."));
            used.Add(pins[signal] = free[0]);
        }

        foreach (var (signal, pin) in pins)
        {
            var wire = _wires.FirstOrDefault(w => w.Signal == signal);
            if (wire is null)
                _wires.Add(wire = new Wire(Id, signal));
            wire.PlugInto(controller.Id, pin);
        }
        IsSimulated = controller.IsSimulated;
    }

    public void Disconnect() => _wires.Clear();

    public void ChangePin(Signal signal, int pin, IEnumerable<int> usedPins)
    {
        var wire = _wires.FirstOrDefault(w => w.Signal == signal) ?? throw new ArgumentException(T($"'{DisplayName}' hat keine Leitung {signal}."), nameof(signal));
        if (pin == wire.Pin)
            return;
        if (!Esp32.PinsFor(Wiring.ModeOf(signal)).Contains(pin))
            throw new ArgumentException(T($"GPIO {pin} taugt nicht für diese Leitung."), nameof(pin));
        if (usedPins.Contains(pin))
            throw new ConflictException(T($"GPIO {pin} ist schon belegt."));
        wire.PlugInto(wire.ControllerId, pin);
    }

    // Die Steuerung wurde von simuliert auf echt umgestellt oder zurück.
    public void Follow(Station controller) => IsSimulated = controller.IsSimulated;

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
