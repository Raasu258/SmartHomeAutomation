using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Fährt eine Strecke wie ein echter Motor: anfahren, höchstens so schnell wie erlaubt, rechtzeitig vor dem Ziel bremsen.
internal sealed class Motor
{
    public static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(50);   // so fein muss gerechnet werden

    public double Speed { get; private set; }     // m/s
    public double LoadKg { get; private set; }
    public double Effort { get; private set; }    // % seiner Kraft

    public MotorState State => new(Math.Round(Speed, 3), Math.Round(LoadKg, 2), Math.Round(Effort));

    public void Stop() => (Speed, Effort) = (0, 0);

    // Rückgabe: wie weit es in dieser Zeit ging, nie weiter als distance. seconds höchstens ein Tick.
    public double Move(MotorDrive drive, MotorLoad load, double loadKg, double distance, double seconds)
    {
        LoadKg = loadKg;
        var before = Speed;
        // Bremsweg = v² / 2a. Umgestellt: So schnell darf es höchstens sein, um am Ziel zu stehen.
        var allowed = Math.Min(drive.MaxSpeed, Math.Sqrt(2 * MotorDrive.GentleAcceleration * distance));
        Speed = Math.Min(allowed, Speed + drive.Acceleration(load) * seconds);
        Effort = drive.Effort(load, (Speed - before) / seconds);

        const double closeEnough = 0.0002;   // sonst wird der Bremsweg immer kürzer und endet nie
        var moved = Speed * seconds;
        if (distance - moved > closeEnough)
            return moved;
        Stop();
        return distance;
    }
}
