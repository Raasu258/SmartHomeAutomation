namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Der Weg des Bands: eine gerade Strecke, so lang wie das Band breit ist. Von dort schiebt es den Topf zur Seite auf eine
// Station. Planer und Simulator rechnen beide damit, deshalb liegt es hier.
public sealed record BeltTrack(double X, double Z, double Width, int Rotation)
{
    public const double Reach = 0.6;   // so weit neben dem Band (bis zur Mitte der Station) kommt der Schieber, Meter

    private (double X, double Z) Direction =>   // so herum dreht auch die 3D-Ansicht
        (Math.Cos(Rotation * Math.PI / 180), -Math.Sin(Rotation * Math.PI / 180));

    public static BeltTrack Of(Placement belt) => new(belt.X, belt.Z, belt.Width, belt.Rotation);

    public (double X, double Z) Start => At(-Width / 2);

    // Die Stelle auf dem Band, die einem Punkt am nächsten ist.
    public (double X, double Z) ClosestTo(double x, double z)
    {
        var along = (x - X) * Direction.X + (z - Z) * Direction.Z;
        return At(Math.Clamp(along, -Width / 2, Width / 2));
    }

    private (double X, double Z) At(double along) => (X + along * Direction.X, Z + along * Direction.Z);

    public bool Reaches(double x, double z)
    {
        var (beltX, beltZ) = ClosestTo(x, z);
        return Math.Sqrt((x - beltX) * (x - beltX) + (z - beltZ) * (z - beltZ)) <= Reach;
    }
}
