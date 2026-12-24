namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Der Motor des Bands. Torque: Drehmoment an der Antriebsrolle in Nm, also nach einem Getriebe. MaxSpeed in m/s.
//
//   Kraft am Band     = Drehmoment / Radius der Rolle
//   Reibung           = 0,3 × Gewicht × g          (Gurt und Last gleiten über eine Platte)
//   Beschleunigung    = (Kraft − Reibung) / Masse   (höchstens sanft, sonst schwappt es)
//
// Bleibt nach der Reibung nichts übrig, steht das Band. Planer und Simulator rechnen beide hiermit.
public sealed record BeltDrive(double Torque, double MaxSpeed)
{
    public static readonly BeltDrive Default = new(Torque: 1, MaxSpeed: 0.2);

    public const double RollerRadius = 0.025;         // m
    public const double GentleAcceleration = 0.2;     // m/s²
    public const double SlowestAcceleration = 0.05;   // darunter gilt der Motor als überlastet

    private const double Friction = 0.3;
    private const double Gravity = 9.81;
    private const double BeltKgPerMeter = 0.4;

    // loadKg: Topf oder Dose mit Inhalt. length: Länge des Bands.
    public double Acceleration(double loadKg, double length) =>
        Math.Min(GentleAcceleration, (Force - FrictionForce(loadKg, length)) / MovingMass(loadKg, length));

    // Wie viel Prozent seiner Kraft der Motor braucht.
    public double Effort(double loadKg, double length, double acceleration) =>
        Math.Clamp((FrictionForce(loadKg, length) + MovingMass(loadKg, length) * acceleration) / Force * 100, 0, 100);

    // Schwerste Last, die sich noch bewegen lässt: die Formel von Acceleration, nach dem Gewicht aufgelöst.
    public double MaxLoad(double length) => Math.Max(0,
        (Force - Friction * Gravity * UpperBelt(length) - SlowestAcceleration * 2 * UpperBelt(length))
        / (Friction * Gravity + SlowestAcceleration));

    private double Force => Torque / RollerRadius;

    // Oben trägt der Gurt die Last und reibt, unten läuft er frei zurück. Bewegt werden muss beides.
    private static double UpperBelt(double length) => BeltKgPerMeter * length;
    private static double MovingMass(double loadKg, double length) => loadKg + 2 * UpperBelt(length);
    private static double FrictionForce(double loadKg, double length) => Friction * Gravity * (loadKg + UpperBelt(length));
}
