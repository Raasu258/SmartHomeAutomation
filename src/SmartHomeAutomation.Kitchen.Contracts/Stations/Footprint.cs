namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Grundfläche und Höhe einer Station, gesehen von einer anderen (dem Bezug): Along ist deren Längsrichtung, Side nach vorne.
// So ist egal, wie beide im Raum gedreht sind.
public readonly record struct Footprint(double Along, double Side, double Length, double Depth, double Bottom, double Top)
{
    private const double Tolerance = 0.005;

    public static Footprint Of(Placement place, Placement reference)
    {
        var (along, side) = ToLocal(place.X, place.Z, reference);
        // Schräg gestellt: großzügig rechnen, lieber etwas Luft als ineinander.
        var turn = ((place.Rotation - reference.Rotation) % 180 + 180) % 180;
        var (length, depth) = turn switch
        {
            0 => (place.Width, place.Depth),
            90 => (place.Depth, place.Width),
            _ => (Math.Max(place.Width, place.Depth), Math.Max(place.Width, place.Depth))
        };
        return new Footprint(along, side, length, depth, place.Y, place.Y + place.Height);
    }

    public bool Overlaps(Footprint other) => GapTo(other) < -Tolerance && OverlapsInHeight(other);

    public bool OverlapsInHeight(Footprint other) => Bottom < other.Top - Tolerance && other.Bottom < Top - Tolerance;

    // Abstand von Wand zu Wand, von oben gesehen. Negativ = stehen ineinander.
    public double GapTo(Footprint other) => Math.Max(
        Math.Abs(Along - other.Along) - (Length + other.Length) / 2,
        Math.Abs(Side - other.Side) - (Depth + other.Depth) / 2);

    public static (double Along, double Side) ToLocal(double x, double z, Placement reference)
    {
        var (sin, cos) = Math.SinCos(reference.Rotation * Math.PI / 180);
        var (dx, dz) = (x - reference.X, z - reference.Z);
        return (dx * cos - dz * sin, dx * sin + dz * cos);
    }

    public static (double X, double Z) ToRoom(double along, double side, Placement reference)
    {
        var (sin, cos) = Math.SinCos(reference.Rotation * Math.PI / 180);
        return (reference.X + along * cos + side * sin, reference.Z - along * sin + side * cos);
    }
}
