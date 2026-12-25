namespace SmartHomeAutomation.Simulator.Model;

// Der kleine Wagen im Gang vor den Fächern (siehe ShelfGrid). Fährt gleichzeitig zur Seite und in die Höhe und hat eine Gabel,
// mit der er etwas aus einem Fach zieht oder hineinschiebt. Bleibt nach einer Störung dort stehen, wo er war.
internal sealed class Shuttle
{
    public const double Speed = 0.4;                                              // m/s, in jede Richtung
    private static readonly TimeSpan ReachTime = TimeSpan.FromSeconds(1);

    // Vom Schrank aus gesehen, Meter. Die Höhe ist die, in der etwas auf der Gabel steht.
    public double Along { get; private set; }
    public double Height { get; private set; } = 0.02;
    public double Reach { get; private set; }     // 0 = Gabel im Gang, 1 = im Fach

    public int Sideways { get; private set; }     // fährt gerade nach rechts (1) oder links (-1)
    public int Upwards { get; private set; }

    public void Stop() => (Sideways, Upwards) = (0, 0);

    // true = ist da. Die Gabel kommt immer erst zurück, sonst reißt sie das halbe Regal mit.
    public bool DriveTo(double along, double height, TimeSpan time)
    {
        if (Reach > 0)
        {
            MoveFork(isOut: false, time);
            return false;
        }
        var step = Speed * time.TotalSeconds;
        (Along, Sideways) = Approach(Along, along, step);
        (Height, Upwards) = Approach(Height, height, step);
        return Sideways == 0 && Upwards == 0;
    }

    public bool MoveFork(bool isOut, TimeSpan time)
    {
        Stop();
        Reach = Math.Clamp(Reach + (isOut ? 1 : -1) * (time / ReachTime), 0, 1);
        return Reach == (isOut ? 1 : 0);
    }

    // Direction 0 = angekommen
    private static (double Position, int Direction) Approach(double position, double target, double step)
    {
        var distance = target - position;
        return Math.Abs(distance) <= step ? (target, 0) : (position + Math.Sign(distance) * step, Math.Sign(distance));
    }
}
