namespace SmartHomeAutomation.Kitchen.Contracts.Vessels;

// Der Korb der Spülmaschine (40 × 40 cm, wie bei Gläserspülern): sechs Dosen, oder ein Topf auf dem Platz von dreien.
public static class DishRack
{
    public const int Places = 6;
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
