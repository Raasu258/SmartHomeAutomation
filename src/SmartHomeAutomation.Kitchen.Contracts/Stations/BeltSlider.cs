namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Der Schieber am Rand des Bands. Er fährt an ihm entlang und hat einen Arm mit einem Elektromagneten. Töpfe für Induktion sind
// magnetisch, deshalb kann er sie damit auf eine Station schieben und auch wieder herunterziehen.
//
// Geht nur, wenn Band und Stationen gleich hoch sind. Er steht immer auf der Seite gegenüber der Station. Meter, von der Mitte
// des Bands aus gesehen.
public static class BeltSlider
{
    public const double Home = 0.13;         // hier steht der Wagen, neben dem Band
    public const double PotRadius = 0.115;   // so weit vor der Mitte des Topfs liegt der Magnet an
    public const double Speed = 0.4;         // m/s, am Band entlang
    public const double ArmSpeed = 0.2;      // m/s, vor und zurück. Langsam, damit nichts überschwappt
}
