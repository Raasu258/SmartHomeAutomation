using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application;

// Sucht für eine Station den nächsten freien Platz am Band: daneben oder an einem Ende. Dort dreht sie sich mit der
// Vorderseite zum Band.
//
// Gerechnet wird aus Sicht des Bands: "Along" ist die Strecke entlang, "Side" der Abstand quer dazu. So ist egal, wie
// das Band im Raum steht.
internal static class BeltDock
{
    private const double Gap = 0.01;
    private const double Step = 0.05;
    private const double MaxSideAtEnd = 0.4;   // an den Enden darf eine Station so weit versetzt stehen bleiben

    private readonly record struct Footprint(double Along, double Side, double Length, double Depth, double Bottom, double Top)
    {
        public bool Overlaps(Footprint other) =>
            Math.Abs(Along - other.Along) < (Length + other.Length) / 2 - Gap / 2
            && Math.Abs(Side - other.Side) < (Depth + other.Depth) / 2 - Gap / 2
            && Bottom < other.Top - Gap / 2 && other.Bottom < Top - Gap / 2;
    }

    // null = kein Platz mehr frei
    public static Placement? Find(Placement station, Placement belt, IEnumerable<Station> others)
    {
        var obstacles = others.Where(o => o.Kind is not (StationKind.Wall or StationKind.Transporter)).Select(o => ToFootprint(o.Placement, belt)).ToList();
        var (along, side) = ToBelt(station, belt);
        var direction = side > 0 ? 1 : -1;
        var beside = direction * ((belt.Depth + station.Depth) / 2 + Gap);
        var end = (belt.Width + station.Width) / 2 + Gap;
        var sideAtEnd = Math.Clamp(side, -MaxSideAtEnd, MaxSideAtEnd);

        var places = new List<(double Along, double Side)> { (-end, sideAtEnd), (end, sideAtEnd) };
        var last = Math.Max(0, (belt.Width - station.Width) / 2);
        places.Add((Math.Clamp(along, -last, last), beside));   // am liebsten genau dort, wo sie schon steht
        for (var x = -last; x <= last; x += Step)
            places.Add((x, beside));

        var track = belt.ToTrack();
        return places
            .OrderBy(p => Math.Pow(p.Along - along, 2) + Math.Pow(p.Side - side, 2))
            .Where(p => !obstacles.Any(new Footprint(p.Along, p.Side, station.Width, station.Depth, station.Y, station.Y + station.Height).Overlaps))
            .Select(p => ToRoom(p.Along, p.Side, station, belt, turned: direction > 0))
            .FirstOrDefault(p => track.Reaches(p.X, p.Z));
    }

    public static BeltTrack ToTrack(this Placement belt) => new(belt.X, belt.Z, belt.Width, belt.Rotation);

    private static Footprint ToFootprint(Placement other, Placement belt)
    {
        var (along, side) = ToBelt(other, belt);
        // Schräg gestellt: großzügig rechnen, lieber etwas Luft als ineinander.
        var turn = ((other.Rotation - belt.Rotation) % 180 + 180) % 180;
        var (length, depth) = turn switch
        {
            0 => (other.Width, other.Depth),
            90 => (other.Depth, other.Width),
            _ => (Math.Max(other.Width, other.Depth), Math.Max(other.Width, other.Depth))
        };
        return new Footprint(along, side, length, depth, other.Y, other.Y + other.Height);
    }

    private static (double Along, double Side) ToBelt(Placement place, Placement belt)
    {
        var (sin, cos) = Math.SinCos(belt.Rotation * Math.PI / 180);
        var (dx, dz) = (place.X - belt.X, place.Z - belt.Z);
        return (dx * cos - dz * sin, dx * sin + dz * cos);
    }

    private static Placement ToRoom(double along, double side, Placement station, Placement belt, bool turned)
    {
        var (sin, cos) = Math.SinCos(belt.Rotation * Math.PI / 180);
        return station with
        {
            X = Math.Round(belt.X + along * cos + side * sin, 3),
            Z = Math.Round(belt.Z - along * sin + side * cos, 3),
            Rotation = (belt.Rotation + (turned ? 180 : 0)) % 360
        };
    }
}
