namespace SmartHomeAutomation.Simulator.Model;

// Ein Ort im Raum, Meter. Y = Höhe über dem Boden.
internal readonly record struct Point(double X, double Y, double Z)
{
    public double DistanceTo(Point other) =>
        Math.Sqrt((X - other.X) * (X - other.X) + (Y - other.Y) * (Y - other.Y) + (Z - other.Z) * (Z - other.Z));

    // Höchstens reach weit Richtung Ziel.
    public Point Towards(Point target, double reach)
    {
        var distance = DistanceTo(target);
        if (distance <= reach + 1e-9)
            return target;
        var part = reach / distance;
        return new Point(X + (target.X - X) * part, Y + (target.Y - Y) * part, Z + (target.Z - Z) * part);
    }
}

// Was durch die Küche fährt: ein Topf oder eine Dose. Es ist immer bei genau einem Gerät, und nur das bewegt es und meldet,
// wo es ist. Fällt das Gerät aus, bleibt die Ladung dort stehen, und eine Wiederholung macht dort weiter.
internal abstract class Cargo
{
    public Guid? HolderId { get; set; }   // null = noch nirgends
    public Point Position { get; set; }
    public abstract double Kilograms { get; }
    public double Tilt { get; set; }      // Grad, solange ein Greifer oder der Wendearm es hält
    public virtual bool IsLoose => true;   // kann mitgenommen werden. false = steht fest an seinem Platz
}
