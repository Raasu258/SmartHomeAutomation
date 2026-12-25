namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Was am Herd mehrere Produkte bereithält. Anders als in den Schränken (ShelfGrid) hängt die Zahl der Plätze nicht von der
// Größe ab.
//
// Die Plätze sind ab 1 nummeriert. "Stellung" des Gewürzkarussells = welcher gerade vorne beim Arm steht, dazwischen mit Komma.
public static class Carousel
{
    public const int SpicePlaces = 8;           // Behälter im Gewürzkarussell
    public const int Bottles = 2;               // Flaschen am Auslauf. Jede braucht ihre eigene Pumpe (Wiring)

    public const double MaxInSpoon = 20;        // Gramm, die auf einmal zum Topf fahren. Mehr dauert mehrere Fahrten
    public const double SpoonParked = 0;        // Grad: Der Löffel wartet vorne, genau unter dem Auslass der Behälter

    public const double Speed = 0.2;            // m/s am Rand des Tellers
    public const double SpiceSpacing = 0.08;    // Abstand von Behälter zu Behälter, m

    // Weg von einer Stellung zu einem Platz, in Plätzen. Es geht im Kreis, also immer kürzer herum: negativ = rückwärts.
    public static double Distance(double position, int place, int places)
    {
        var forward = ((place - position) % places + places) % places;
        return forward <= places / 2.0 ? forward : forward - places;
    }
}
