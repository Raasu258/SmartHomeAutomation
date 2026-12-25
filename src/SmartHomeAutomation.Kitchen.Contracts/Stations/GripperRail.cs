namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Die Schiene mit dem Greifer über Band und Herden. Er nimmt eine Dose vom Band, senkt sie bis in die Öffnung des Topfs und
// kippt sie dort langsam aus. So fällt nichts tief, und es spritzt nicht.
//
// Alle Maße in Metern. Punkte gibt er vom Bauteil aus an: Along längs der Schiene, Side quer dazu, Height über ihrer
// Unterkante, also fast immer negativ.
public static class GripperRail
{
    public const double MaxSide = 0.45;        // so weit neben die Schiene reicht er
    public const double TravelHeight = -0.12;  // so hoch hängt er beim Fahren
    public const double GripHeight = 0.07;     // so weit über dem Boden der Dose greift er zu, und darum kippt sie
    public const double PotRim = 0.13;         // Rand des Topfs über dem Herd
    public const double AboveRim = 0.05;       // Greifpunkt beim Auskippen. Die Kante der Dose ist dann schon im Topf

    public static bool Reaches(Placement rail, Placement place)
    {
        var (along, side) = Footprint.ToLocal(place.X, place.Z, rail);
        return Math.Abs(along) <= rail.Width / 2 && Math.Abs(side) <= MaxSide;
    }
}
