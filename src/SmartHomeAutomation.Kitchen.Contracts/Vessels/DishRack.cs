namespace SmartHomeAutomation.Kitchen.Contracts.Vessels;

// Der Korb der Spülmaschine (40 × 40 cm, wie bei Gläserspülern): sechs Dosen, oder ein Topf auf dem Platz von dreien.
public static class DishRack
{
    public const int Places = 6;
    // Mitte eines Platzes, von der Mitte des Korbs aus gesehen, Meter. Platz 1 bis 3 links, 4 bis 6 rechts.
    public static (double Along, double Side) PositionOf(VesselKind kind, int slot, double width, double depth) =>
        ((slot <= 3 ? -1 : 1) * width * 0.22, kind == VesselKind.Pot ? 0 : ((slot - 1) % 3 - 1) * depth * 0.27);

    public const int WashSeconds = 120;   // Programm
    public const int DrySeconds = 120;    // danach steht der Korb oben und dampft ab

    public static int SizeOf(VesselKind kind) => kind == VesselKind.Pot ? 3 : 1;

    // Erster freier Platz. null = passt nicht mehr hinein. Töpfe kommen nach links, Dosen nach rechts, sonst zerstückeln sie den Korb.
    public static int? FindPlace(VesselKind kind, IEnumerable<(VesselKind Kind, int Place)> inside)
    {
        var used = inside.SelectMany(v => Enumerable.Range(v.Place, SizeOf(v.Kind))).ToHashSet();
        var size = SizeOf(kind);
        var places = Enumerable.Range(0, Places / size).Select(i => 1 + i * size);
        if (kind == VesselKind.Box)
            places = places.Reverse();
        return places.Select(p => (int?)p).FirstOrDefault(p => !Enumerable.Range(p!.Value, size).Any(used.Contains));
    }
}
