namespace SmartHomeAutomation.Simulator.Model;

// Der Topf und sein Inhalt. Vereinfacht: Alles darin verhält sich beim Erwärmen wie Wasser. Bei Suppe, Nudeln und Reis
// stimmt das ungefähr, weil das meiste darin wirklich Wasser ist.
internal sealed class Pot
{
    public const double RoomTemperature = 20;
    private const double BoilingPoint = 100;

    private const double WaterHeat = 4.18;       // J pro Gramm und Grad
    private const double PotHeat = 500;          // J pro Grad: etwa 1 kg Edelstahl
    private const double HeatLoss = 1.5;         // W pro Grad über Raumtemperatur

    public double Grams { get; private set; }
    public double Temperature { get; private set; } = RoomTemperature;

    // Kaltes in Heißes: Die Temperatur mischt sich nach Wärmemenge. Deshalb hört Nudelwasser kurz auf zu kochen.
    public void Add(double grams)
    {
        var before = HeatCapacity;
        Grams += grams;
        Temperature = (before * Temperature + grams * WaterHeat * RoomTemperature) / HeatCapacity;
    }

    // watt = Leistung, die im Topf ankommt. 0 = steht nur da und kühlt ab.
    public void Advance(double watt, double seconds)
    {
        var netWatt = watt - HeatLoss * (Temperature - RoomTemperature);
        Temperature += netWatt * seconds / HeatCapacity;

        // Über 100 °C verdampft das Wasser, statt heißer zu werden. (Dass es dabei weniger wird, fehlt hier.)
        if (Grams > 0)
            Temperature = Math.Min(Temperature, BoilingPoint);
        Temperature = Math.Max(Temperature, RoomTemperature);
    }

    private double HeatCapacity => PotHeat + Grams * WaterHeat;
}
