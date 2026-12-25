using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Application;

// Sucht für eine Station den nächsten freien Platz, an dem sie mit dem Band verbunden ist. Gerechnet wird aus Sicht des
// Bands oder des Aufzugs (siehe Footprint), so ist egal, wie sie im Raum stehen.
internal static class BeltDock
{
    private const double Gap = 0.01;
    private const double Step = 0.05;
    private const double MaxSideAtEnd = 0.4;   // an den Enden darf eine Station so weit versetzt stehen bleiben

    // Neben dem Band oder an einem Ende, Vorderseite zum Band. null = kein Platz mehr frei
    public static Placement? Find(Placement station, Placement belt, IEnumerable<Station> others, StationKind kind = StationKind.Hob)
    {
        var (along, side) = Footprint.ToLocal(station.X, station.Z, belt);
        var direction = side > 0 ? 1 : -1;
        var beside = direction * ((belt.Depth + station.Depth) / 2 + Gap);
        var end = (belt.Width + station.Width) / 2 + Gap;
        var sideAtEnd = OpeningOf(station, kind) is { } opening ? direction * opening : Math.Clamp(side, -MaxSideAtEnd, MaxSideAtEnd);

        var places = new List<(double Along, double Side)> { (-end, sideAtEnd), (end, sideAtEnd) };
        var last = Math.Max(0, (belt.Width - station.Width) / 2);
        places.Add((Math.Clamp(along, -last, last), beside));   // am liebsten genau dort, wo sie schon steht
        for (var x = -last; x <= last; x += Step)
            places.Add((x, beside));

        var track = BeltTrack.Of(belt);
        return FreePlaces(places, station, belt, others.Where(o => o.Kind != StationKind.Transporter), turn: direction > 0 ? 180 : 0)
            .FirstOrDefault(p => track.Reaches(p.X, p.Z));
    }

    // Links oder rechts neben den Aufzug, in der Höhe, in der die Station jetzt ist.
    public static Placement? FindBeside(Placement station, Placement lift, IEnumerable<Station> others, StationKind kind = StationKind.Hob)
    {
        if (!Footprint.Of(station, lift).OverlapsInHeight(Footprint.Of(lift, lift)))
            return null;   // so weit reicht der Schacht nicht
        var (_, side) = Footprint.ToLocal(station.X, station.Z, lift);
        var beside = (lift.Width + station.Width) / 2 + Gap;
        var backToBack = (station.Depth - lift.Depth) / 2;   // beide mit dem Rücken an derselben Wand
        var maxShift = (lift.Depth + station.Depth) / 2 - Step;
        double[] sides = [Math.Clamp(side, -maxShift, maxShift), backToBack, 0];

        return (OpeningOf(station, kind) is { } opening ? FindAt([-opening]) : null) ?? FindAt(sides);

        Placement? FindAt(double[] shifts) =>
            FreePlaces(shifts.SelectMany(s => new[] { (-beside, s), (beside, s) }), station, lift, others, turn: 0).FirstOrDefault();
    }

    // So weit vor seiner Mitte hat ein Schrank seine Öffnung. Sie soll genau vor dem Band oder Aufzug liegen, dann fährt alles
    // geradeaus. null = hat keine
    private static double? OpeningOf(Placement station, StationKind kind) =>
        ShelfGrid.Of(kind, station.Width, station.Height)?.SideOf(0, station.Depth);

    // Die nächsten zuerst.
    private static IEnumerable<Placement> FreePlaces(
        IEnumerable<(double Along, double Side)> places, Placement station, Placement reference, IEnumerable<Station> others, int turn)
    {
        var (along, side) = Footprint.ToLocal(station.X, station.Z, reference);
        var obstacles = others.Where(o => o.Kind != StationKind.Wall).Select(o => Footprint.Of(o.Placement, reference)).ToList();
        return places
            .OrderBy(p => Math.Pow(p.Along - along, 2) + Math.Pow(p.Side - side, 2))
            .Where(p => !obstacles.Any(new Footprint(p.Along, p.Side, station.Width, station.Depth, station.Y, station.Y + station.Height).Overlaps))
            .Select(p => (Place: Footprint.ToRoom(p.Along, p.Side, reference), Turn: turn))
            .Select(p => station with
            {
                X = Math.Round(p.Place.X, 3), Z = Math.Round(p.Place.Z, 3), Rotation = (reference.Rotation + p.Turn) % 360
            });
    }
}
