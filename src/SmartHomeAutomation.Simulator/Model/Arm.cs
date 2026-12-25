using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Der Schwenkarm von Gewürzkarussell, Auslauf und Abgießer (siehe SwingArm).
internal sealed class Arm
{
    public double Angle { get; private set; } = SwingArm.Parked;

    // Schwenkt ein Stück, immer kürzer herum. true = ist da.
    public bool MoveTo(double angle, TimeSpan time)
    {
        var distance = Math.IEEERemainder(angle - Angle, 360);   // -180 bis 180
        var step = SwingArm.DegreesPerSecond * time.TotalSeconds;
        var isThere = Math.Abs(distance) <= step;
        Angle = isThere ? angle : Angle + Math.Sign(distance) * step;
        return isThere;
    }
}
