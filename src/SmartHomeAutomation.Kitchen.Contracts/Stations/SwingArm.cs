namespace SmartHomeAutomation.Kitchen.Contracts.Stations;

// Gewürzkarussell und Auslauf stehen neben dem Herd und schwenken einen kurzen Arm über den Topf. So kann der Topf auf dem
// Herd stehen bleiben. Zum Dosieren schwenkt der Arm hinaus, danach sofort zurück: Über dem Topf würde Dampf ihn verkleben.
// Am Auslauf ist er ein Rohr, am Karussell trägt er einen Löffel (Carousel).
public static class SwingArm
{
    public const double Reach = 0.5;            // von der Mitte der Station bis zur Mitte des Herds, Meter
    public const double Parked = 180;           // nach hinten, weg vom Topf. Der Löffel parkt woanders: Carousel.SpoonParked
    public const double DegreesPerSecond = 60;

    public static bool Reaches(Placement station, Placement hob) => DistanceTo(hob, station) <= Reach;

    public static double DistanceTo(Placement hob, Placement station)
    {
        var (along, side) = Footprint.ToLocal(hob.X, hob.Z, station);
        return Math.Sqrt(along * along + side * side);
    }

    // Wohin der Arm zeigen muss, in Grad. 0 = nach vorne, 90 = rechts, -90 = links, von der Station aus gesehen.
    public static double AngleTo(Placement hob, Placement station)
    {
        var (along, side) = Footprint.ToLocal(hob.X, hob.Z, station);
        return Math.Atan2(along, side) * 180 / Math.PI;
    }
}
