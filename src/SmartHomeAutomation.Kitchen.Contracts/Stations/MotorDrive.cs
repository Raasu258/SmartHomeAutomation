namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Der Motor von Band oder Aufzug. Torque: Drehmoment an der Antriebsrolle in Nm, also nach einem Getriebe. MaxSpeed in m/s.
//
//   Kraft          = Drehmoment / Radius der Rolle
//   Beschleunigung = (Kraft − Widerstand) / Masse      (höchstens sanft, sonst schwappt es)
//
// Wie groß Widerstand und Masse sind, hängt davon ab, was bewegt wird: siehe MotorLoad. Bleibt keine Kraft übrig, steht der
// Motor. Planer und Simulator rechnen beide hiermit.
public sealed record MotorDrive(double Torque, double MaxSpeed)
{
    public static readonly MotorDrive Default = new(Torque: 1, MaxSpeed: 0.2);

    public const double RollerRadius = 0.025;         // m
    public const double GentleAcceleration = 0.2;     // m/s²
    public const double SlowestAcceleration = 0.05;   // darunter gilt der Motor als überlastet

    private double Force => Torque / RollerRadius;

    public double Acceleration(MotorLoad load) => Math.Min(GentleAcceleration, (Force - load.Resistance) / load.Mass);

    // Kann der Motor das überhaupt anfahren?
    public bool IsOverloaded(MotorLoad load) => Acceleration(load) < SlowestAcceleration;

    // Wie viel Prozent seiner Kraft der Motor braucht.
    public double Effort(MotorLoad load, double acceleration) =>
        Math.Clamp((load.Resistance + load.Mass * acceleration) / Force * 100, 0, 100);

    // Schwerste Last in kg, die sich noch bewegen lässt. loadOf: MotorLoad.OnBelt oder MotorLoad.InLift.
    // Beide wachsen gleichmäßig mit dem Gewicht. Deshalb reichen zwei Punkte, um auszurechnen, wo die Reserve null wird.
    public double MaxLoad(Func<double, MotorLoad> loadOf)
    {
        var (empty, oneKg) = (Reserve(loadOf(0)), Reserve(loadOf(1)));
        return Math.Max(0, empty / (empty - oneKg));
    }

    private double Reserve(MotorLoad load) => Force - load.Resistance - SlowestAcceleration * load.Mass;
}

// Was am Motor hängt. Resistance: Kraft in N, die dagegen hält. Mass: kg, die in Bewegung kommen müssen.
public readonly record struct MotorLoad(double Resistance, double Mass)
{
    private const double Gravity = 9.81;
    private const double BeltFriction = 0.3;      // Gurt gleitet über eine Platte
    private const double BeltKgPerMeter = 0.4;
    private const double CabinKg = 1;
    private const double GuideFriction = 3;       // N, Kabine an ihren Schienen

    // Oben trägt der Gurt die Last und reibt, unten läuft er frei zurück. Bewegt werden muss beides.
    public static MotorLoad OnBelt(double kg, double length) =>
        new(BeltFriction * Gravity * (kg + BeltKgPerMeter * length), kg + 2 * BeltKgPerMeter * length);

    // Die leere Kabine hängt an einem Gegengewicht, das sie genau ausgleicht. Der Motor hebt nur den Inhalt, bewegen muss
    // er beide mit. Abwärts ginge es leichter, gerechnet wird mit dem schweren Fall.
    public static MotorLoad InLift(double kg) => new(Gravity * kg + GuideFriction, kg + 2 * CabinKg);
}
