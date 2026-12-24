namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

public enum BeltAccessKind
{
    Direct,      // steht am Band
    ViaLift,     // ein Aufzug überbrückt die Höhe
    TooFar,
    NeedsLift    // über oder unter dem Band, und kein Aufzug daneben
}

// Wie eine Station mit dem Band verbunden ist. Planer, Simulator und 3D-Ansicht müssen sich dabei einig sein.
public sealed record BeltAccess(BeltAccessKind Kind, Guid? LiftId = null)
{
    private const double MaxGapToLift = 0.1;   // m
    private const double HatchMargin = 0.05;   // die Luke sitzt nie ganz unten,
    private const double HatchSpace = 0.25;    // und darüber muss noch etwas hindurchpassen

    public bool IsConnected => Kind is BeltAccessKind.Direct or BeltAccessKind.ViaLift;

    public static BeltAccess Find(StationKind kind, Placement station, Placement belt, IEnumerable<(Guid Id, Placement Placement)> lifts)
    {
        var isNear = BeltTrack.Of(belt).Reaches(station.X, station.Z);
        // Arbeitsplätze erreicht der Schieber. Nur was etwas aufs Band stellt, muss auf seiner Höhe sein.
        var isLevel = !kind.HandsOver() && kind != StationKind.Lift || IsLevel(station, belt);
        if (isNear && isLevel)
            return new BeltAccess(BeltAccessKind.Direct);

        if (kind.HandsOver())
        {
            foreach (var (id, lift) in lifts)
                if (Find(StationKind.Lift, lift, belt, []).IsConnected && IsBeside(station, lift))
                    return new BeltAccess(BeltAccessKind.ViaLift, id);
        }
        return new BeltAccess(isLevel ? BeltAccessKind.TooFar : BeltAccessKind.NeedsLift);
    }

    // Liegt die Oberseite des Bands zwischen Unter- und Oberkante?
    public static bool IsLevel(Placement station, Placement belt)
    {
        var surface = SurfaceOf(belt);
        return station.Y <= surface && surface <= station.Y + station.Height;
    }

    // In dieser Höhe gibt ein Schrank etwas heraus: so nah am Band, wie es seine Lage erlaubt.
    public static double HatchHeight(Placement storage, Placement belt)
    {
        var lowest = storage.Y + HatchMargin;
        return Math.Clamp(SurfaceOf(belt), lowest, Math.Max(lowest, storage.Y + storage.Height - HatchSpace));
    }

    public static double SurfaceOf(Placement belt) => belt.Y + belt.Height;

    private static bool IsBeside(Placement storage, Placement lift)
    {
        var (a, b) = (Footprint.Of(storage, lift), Footprint.Of(lift, lift));
        return a.GapTo(b) <= MaxGapToLift && a.OverlapsInHeight(b);
    }
}
