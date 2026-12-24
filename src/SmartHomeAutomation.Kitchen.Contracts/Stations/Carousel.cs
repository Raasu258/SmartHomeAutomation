namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Die Fächer eines Schranks hängen an einer Schiene, die innen im Kreis läuft, wie bei einem Paternoster. So kommt jedes
// Fach zur Luke, und nur dort braucht es Greifer und Waage.
//
// Die Fächer sind ab 1 nummeriert. "Stellung" der Schiene = welches Fach gerade an der Luke steht, dazwischen mit Komma.
public static class Carousel
{
    public const double Speed = 0.2;            // m/s
    public const double FreezerShare = 0.35;    // so viel der Höhe gehört bei der Kombi dem Gefrierfach

    private const double Spacing = 0.16;        // Abstand von Fach zu Fach, m
    private const double Border = 0.2;          // Platz zwischen Schiene und Wänden, beide Seiten zusammen

    // So viele Fächer passen hinein. Null = hat keine.
    public static int? PlacesIn(StationKind kind, double width, double height, bool isFrozen = false) => kind switch
    {
        StationKind.FridgeFreezer => Count(width, height * (isFrozen ? FreezerShare : 1 - FreezerShare)),
        _ when kind.IsStorage() => Count(width, height),
        _ => null
    };

    public static double PlacesPerSecond => Speed / Spacing;

    // Weg von einer Stellung zu einem Fach, in Fächern. Es geht im Kreis, also immer kürzer herum: negativ = rückwärts.
    public static double Distance(double position, int place, int places)
    {
        var forward = ((place - position) % places + places) % places;
        return forward <= places / 2.0 ? forward : forward - places;
    }

    private static int Count(double width, double height) =>
        Math.Max(2, (int)(2 * (Math.Max(0, width - Border) + Math.Max(0, height - Border)) / Spacing));
}
