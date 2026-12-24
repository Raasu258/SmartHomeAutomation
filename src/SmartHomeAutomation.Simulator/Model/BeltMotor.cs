using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Bewegt das Band wie ein echter Motor: anfahren, höchstens so schnell wie erlaubt, rechtzeitig vor dem Ziel bremsen.
internal sealed class BeltMotor
{
    public double Speed { get; private set; }     // m/s
    public double LoadKg { get; private set; }
    public double Effort { get; private set; }    // % seiner Kraft

    public void Stop() => (Speed, Effort) = (0, 0);

    // Kann der Motor dieses Gewicht überhaupt anfahren?
    public static bool IsOverloaded(BeltDrive drive, double loadKg, double length) =>
        drive.Acceleration(loadKg, length) < BeltDrive.SlowestAcceleration;

    // Rückgabe: wie weit das Band in dieser Zeit gefahren ist, nie weiter als distance. Nur für kurze Zeiten genau.
    public double Move(BeltDrive drive, double loadKg, double length, double distance, double seconds)
    {
        LoadKg = loadKg;
        var before = Speed;
        // Bremsweg = v² / 2a. Umgestellt: So schnell darf es höchstens sein, um am Ziel zu stehen.
        var allowed = Math.Min(drive.MaxSpeed, Math.Sqrt(2 * BeltDrive.GentleAcceleration * distance));
        Speed = Math.Min(allowed, Speed + drive.Acceleration(loadKg, length) * seconds);
        Effort = drive.Effort(loadKg, length, (Speed - before) / seconds);

        const double closeEnough = 0.0002;   // sonst wird der Bremsweg immer kürzer und endet nie
        var moved = Speed * seconds;
        if (distance - moved > closeEnough)
            return moved;
        Stop();
        return distance;
    }
}
