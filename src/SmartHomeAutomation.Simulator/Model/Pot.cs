using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

internal enum Filling
{
    Dry,     // saugt beim Kochen Wasser auf. Gefrorenes nicht, das bringt seines schon mit
    Water,
    Liquid   // Sauce, Milch, Öl
}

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
    private const double SoakingFrom = 60;       // °C. Darunter quillt fast nichts
    private const double SoakingTime = 300;      // Sekunden, nach denen etwa zwei Drittel aufgesogen sind
    private const double FloorArea = 0.038;      // m², innen 22 cm breit

    // Wärme im Topf, ausgedrückt in Grad. Unter 0 heißt: So viel fehlt noch, bis alles aufgetaut ist.
    private double _heat = RoomTemperature;
    private double _sauce;    // so viel vom Flüssigen ist kein Wasser
    private double _thirst;   // so viel Gramm Wasser saugt das Trockene darin noch auf

    // Die Station, auf der er steht. Das Band hat ihn dorthin geschoben und bleibt für ihn zuständig (HolderId).
    // null = unterwegs oder an einer Luke.
    public Guid? At { get; set; }
    public override bool IsLoose => At is null;

    public double Grams { get; private set; }
    public double Liquid { get; private set; }   // Gramm davon, die sich abgießen lassen

    // Ist es klares Wasser, soll man es im Bild sehen. Ein Löffel Öl ändert daran nichts.
    public double ClearWater => _sauce > Liquid * 0.05 ? 0 : Liquid;
    public override double Kilograms => (Weight.Pot + Grams) / 1000;
    public double Temperature => Math.Max(0, _heat);   // Eis im Wasser hält es bei 0 °C

    // So hoch steht so viel davon im Topf, in Metern.
    public static double HeightOf(double grams) => grams / 1_000_000 / FloorArea;

    // Kaltes in Heißes: Die Temperatur mischt sich nach Wärmemenge. Deshalb hört Nudelwasser kurz auf zu kochen.
    public void Add(double grams, double temperature = RoomTemperature, Filling filling = Filling.Dry)
    {
        if (filling != Filling.Dry)
            Liquid += grams;
        else if (temperature >= 0)
            _thirst += grams * Weight.SoakedUpPerGram;
        if (filling == Filling.Liquid)
            _sauce += grams;

        var joule = temperature < 0 ? grams * (IceHeat * temperature - MeltHeat) : grams * WaterHeat * temperature;
        var before = HeatCapacity;
        Grams += grams;
        _heat = (before * _heat + joule) / HeatCapacity;
    }

    // Zurück kommt, wie viel wirklich noch da war.
    public double Drain(double grams)
    {
        grams = Math.Min(grams, Liquid);
        _sauce -= Liquid > 0 ? _sauce * grams / Liquid : 0;
        Liquid -= grams;
        Grams -= grams;
        return grams;
    }

    // watt = Leistung, die im Topf ankommt. 0 = steht nur da und kühlt ab.
    public void Advance(double watt, double seconds)
    {
        var netWatt = watt - HeatLoss * (Temperature - RoomTemperature);
        _heat += netWatt * seconds / HeatCapacity;

        // Über 100 °C verdampft das Wasser, statt heißer zu werden. (Dass es dabei weniger wird, fehlt hier.)
        if (Grams > 0)
            _heat = Math.Min(_heat, BoilingPoint);

        if (Temperature < SoakingFrom)
            return;
        var soaked = Math.Min(Liquid, _thirst * (1 - Math.Exp(-seconds / SoakingTime)));
        Liquid -= soaked;
        _thirst -= soaked;
    }

    private double HeatCapacity => PotHeat + Grams * WaterHeat;
}
