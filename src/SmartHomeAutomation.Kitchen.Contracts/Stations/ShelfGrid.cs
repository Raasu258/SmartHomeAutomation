namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Das Regal in einem Schrank: gleich große Fächer dicht an dicht, davor ein Gang. Darin fährt ein Shuttle nach rechts, links,
// oben und unten, zieht das gesuchte Fach heraus und bringt es zur Luke. Zusammen drei Motoren, egal wie viele Fächer es gibt.
//
// Fächer sind ab 1 nummeriert, unten links angefangen. Alle Maße in Metern, gesehen von der Mitte der Unterseite des Schranks.
public sealed record ShelfGrid(int Columns, int Rows, double CellWidth, double CellHeight, double CellDepth, double Aisle, double Bottom)
{
    public const double FreezerShare = 0.35;   // so viel der Höhe gehört bei der Kombi dem Gefrierfach
    private const double Wall = 0.02;

    public int Places => Columns * Rows;

    // null = hat kein Regal. isFrozen: Bei der Kombi hat jeder Teil sein eigenes, das Shuttle bedient beide.
    public static ShelfGrid? Of(StationKind kind, double width, double height, bool isFrozen = false)
    {
        var isForPots = kind == StationKind.PotStorage;
        if (!isForPots && !kind.IsStorage())
            return null;

        var split = kind == StationKind.FridgeFreezer ? height * FreezerShare : 0;
        var (bottom, top) = isFrozen && split > 0 ? (0, split) : (split, height);
        // Eine Dose ist 13 cm breit, ein Topf mit Griffen 28 cm. Der Gang muss so tief sein wie das, was darin fährt.
        var (cellWidth, cellHeight, cellDepth, aisle) = isForPots ? (0.3, 0.2, 0.24, 0.26) : (0.14, 0.15, 0.15, 0.16);
        return new ShelfGrid(Count(width, cellWidth), Count(top - bottom, cellHeight), cellWidth, cellHeight, cellDepth, aisle, bottom + Wall);
    }

    // Mitte der Unterseite des Fachs. Along: nach rechts.
    public (double Along, double Height) PositionOf(int slot)
    {
        var (row, column) = Math.DivRem(slot - 1, Columns);
        // Wurde der Schrank nachträglich verkleinert, kann ein Fach außerhalb liegen. Dann zählt das oberste.
        return ((column - (Columns - 1) / 2.0) * CellWidth, Bottom + Math.Min(row, Rows - 1) * CellHeight);
    }

    // Wie weit vorne etwas ist: reach 0 = im Gang, 1 = in seinem Fach. depth: Tiefe des ganzen Schranks.
    public double SideOf(double reach, double depth)
    {
        var inAisle = depth / 2 - Aisle / 2;
        return inAisle - reach * (Aisle + CellDepth) / 2;
    }

    private static int Count(double space, double cell) => Math.Max(1, (int)((space - 2 * Wall) / cell + 1e-9));
}
