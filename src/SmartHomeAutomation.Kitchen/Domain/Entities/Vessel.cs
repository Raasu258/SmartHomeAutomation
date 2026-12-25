using SmartHomeAutomation.Kitchen.Contracts.Vessels;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Domain.Entities;

// Ein Topf oder eine Dose der 3D-Küche: wo er steht und was darin war.
internal sealed class Vessel
{
    public Guid Id { get; private set; }
    public VesselKind Kind { get; private set; }
    public int Number { get; private set; }             // ab 1, je Art eindeutig
    public Guid StationId { get; private set; }         // steht immer irgendwo, unterwegs ist das Band oder Aufzug
    public int? Slot { get; private set; }              // Fach im Schrank oder Platz im Spülkorb
    public SoilLevel Soil { get; private set; }
    public List<Guid> Contents { get; private set; } = [];   // Produkte seit dem letzten Spülen. Ohne FK, sie liegen im Inventory-Modul
    public DateTime? UsedAt { get; private set; }       // wann zuletzt etwas hineinkam

    private Vessel() { }  // für EF Core

    internal Vessel(VesselKind kind, int number, Guid stationId, int slot)
    {
        EnumGuard.ThrowIfUndefined(kind);
        Id = Guid.CreateVersion7();
        (Kind, Number, StationId, Slot) = (kind, number, stationId, slot);
    }

    public VesselState ToState() => new(Id, Kind, Number, StationId, Slot, Soil, [.. Contents], UsedAt);

    // Übernimmt, was ein Schritt der Küche mit ihm gemacht hat.
    public void Apply(VesselState state)
    {
        EnumGuard.ThrowIfUndefined(state.Soil);
        (StationId, Slot) = (state.StationId, state.Slot);
        if (state.Soil == SoilLevel.Clean)
            Wash();
        else if (state.Soil != Soil || !state.Contents.SequenceEqual(Contents))
            (Soil, Contents, UsedAt) = (state.Soil, [.. state.Contents], DateTime.UtcNow);
    }

    public void Wash() => (Soil, Contents, UsedAt) = (SoilLevel.Clean, [], null);
}

// Dasselbe als Wert. Damit rechnet der Planer durch, was unterwegs passiert, ohne die echten Behälter anzufassen.
internal sealed record VesselState(
    Guid Id, VesselKind Kind, int Number, Guid StationId, int? Slot,
    SoilLevel Soil, IReadOnlyList<Guid> Contents, DateTime? UsedAt)
{
    public bool IsClean => Soil == SoilLevel.Clean;
}
