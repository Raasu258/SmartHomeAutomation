namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Der Abgießer steht neben dem Herd. Sein Arm fährt ein Sieb über den Topf, senkt es bis auf den Boden, und eine Schlauchpumpe
// drückt das Wasser in den Abfluss. So muss niemand einen heißen Topf kippen.
//
// Geparkt hängt das Sieb in einem kleinen Becken gleich hinter der Säule. Dort wird es nach jedem Abgießen heiß gespült.
//
// Alle Maße in Metern. Höhen zählen ab dem Fuß der Station und meinen die Unterkante des Siebs.
public static class DrainArm
{
    public const double MaxReach = 0.65;       // von der Säule bis zur Mitte des Herds. Weiter als SwingArm, der Arm fährt mit eigenem Motor aus
    public const double Parked = 0.08;         // so weit ist das Becken von der Säule weg
    public const double InBasin = 0.03;
    public const double Raised = 0.44;         // so hoch hängt das Sieb beim Schwenken: über Topf und Gewürzkarussell
    public const double AbovePotFloor = 0.01;

    public const double GramsPerSecond = 25;   // 1,5 Liter pro Minute
    public const double LeftInPot = 50;        // so viel Gramm Wasser bekommt das Sieb nicht mit. Für die Sauce gerade recht

    // Fast kochendes Wasser verdampft im Schlauch, sobald die Pumpe daran saugt, und dann fördert sie nichts mehr.
    // Der Planer kühlt deshalb vorher mit kaltem Wasser ab, mit etwas Abstand zur Grenze.
    public const double Hottest = 90;          // °C
    public const double CooledDown = 80;

    public static bool Reaches(Placement station, Placement hob) => SwingArm.DistanceTo(hob, station) <= MaxReach;
}
