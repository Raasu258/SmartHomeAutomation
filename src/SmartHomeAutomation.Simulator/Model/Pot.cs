using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Ein Topf und sein Inhalt. Vereinfacht: Alles darin verhält sich beim Erwärmen wie Wasser. Bei Suppe, Nudeln und Reis
// stimmt das ungefähr, weil das meiste darin wirklich Wasser ist.
internal sealed class Pot : Cargo
{
    public const double RoomTemperature = 20;
    private const double BoilingPoint = 100;

    private const double WaterHeat = 4.18;       // J pro Gramm und Grad
    private const double IceHeat = 2.1;          // dasselbe, solange es gefroren ist
    private const double MeltHeat = 334;         // J pro Gramm: Auftauen braucht so viel Wärme wie Wasser um 80 Grad zu erwärmen
    private const double PotHeat = 500;          // J pro Grad: etwa 1 kg Edelstahl
    private const double HeatLoss = 1.5;         // W pro Grad über Raumtemperatur

    // Wärme im Topf, ausgedrückt in Grad. Unter 0 heißt: So viel fehlt noch, bis alles aufgetaut ist.
    private double _heat = RoomTemperature;

    // Die Station, auf der er steht. Das Band hat ihn dorthin geschoben und bleibt für ihn zuständig (HolderId).
    // null = unterwegs oder an einer Luke.
    public Guid? At { get; set; }
    public override bool IsLoose => At is null;

    public double Grams { get; private set; }
    public override double Kilograms => (Weight.Pot + Grams) / 1000;
    public double Temperature => Math.Max(0, _heat);   // Eis im Wasser hält es bei 0 °C

    // Kaltes in Heißes: Die Temperatur mischt sich nach Wärmemenge. Deshalb hört Nudelwasser kurz auf zu kochen.
    public void Add(double grams, double temperature = RoomTemperature)
    {
        var joule = temperature < 0 ? grams * (IceHeat * temperature - MeltHeat) : grams * WaterHeat * temperature;
        var before = HeatCapacity;
        Grams += grams;
        _heat = (before * _heat + joule) / HeatCapacity;
    }

    // watt = Leistung, die im Topf ankommt. 0 = steht nur da und kühlt ab.
    public void Advance(double watt, double seconds)
    {
        var netWatt = watt - HeatLoss * (Temperature - RoomTemperature);
        _heat += netWatt * seconds / HeatCapacity;

        // Über 100 °C verdampft das Wasser, statt heißer zu werden. (Dass es dabei weniger wird, fehlt hier.)
        if (Grams > 0)
            _heat = Math.Min(_heat, BoilingPoint);
    }

    private double HeatCapacity => PotHeat + Grams * WaterHeat;
}
