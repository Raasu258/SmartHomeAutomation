using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Schätzt, was gerade im Topf ist: wie schwer, wie heiß, wie viel davon Wasser. Daraus ergibt sich, wie lange das Erhitzen dauert
// und wie viel abzugießen ist. Muss nicht genau stimmen: Der Herd misst selbst, und der Abgießer hört auf, wenn Luft kommt.
internal sealed class PotEstimate
{
    private const double HobWatt = 1600;       // was von einer 2000-W-Platte etwa im Topf ankommt
    private const double HeatLoss = 1.5;       // W pro Grad über Raumtemperatur
    private const double FrozenHeat = -89;     // Gefrorenes zählt wie Wasser mit so viel Grad: So viel Wärme braucht das Auftauen
    private const double WaterHeat = 4.18;     // J pro Gramm und Grad
    private const double EmptyPotGrams = 120;  // so viel Wasser bräuchte dieselbe Wärme wie ein leerer Topf
    private const double RoomTemperature = 20;
    private const double Rounding = 50;        // Gramm

    private double _grams = EmptyPotGrams;
    private double _temperature = RoomTemperature;
    private double _liquid;   // Wasser, das nichts aufsaugen wird

    // Kaltes kommt zu Heißem.
    public void Add(double grams, bool isLiquid, bool isFrozen)
    {
        var temperature = isFrozen ? FrozenHeat : RoomTemperature;
        (_grams, _temperature) = (_grams + grams, (_grams * _temperature + grams * temperature) / (_grams + grams));
        if (isLiquid)
            _liquid += grams;
        else if (!isFrozen)
            _liquid -= grams * Weight.SoakedUpPerGram;
    }

    // So lange braucht die Platte ungefähr. Danach ist der Topf so heiß wie verlangt. power: Prozent, null = voll
    public TimeSpan HeatUp(int target, int? power)
    {
        var before = _temperature;
        _temperature = Math.Max(before, target);
        var loss = HeatLoss * Math.Max(0, (target - RoomTemperature) / 2);   // im Mittel, denn der Topf wird ja erst heiß
        var watt = Math.Max(100, HobWatt * (power ?? 100) / 100 - loss);
        return TimeSpan.FromSeconds(Math.Max(0, target - before) * _grams * WaterHeat / watt);
    }

    // So viel kaltes Wasser muss dazu, damit sich der Rest abpumpen lässt (DrainArm.Hottest). 0 = ist schon kühl genug
    public decimal WaterToCoolDown => _temperature <= DrainArm.CooledDown ? 0
        : (decimal)(Math.Ceiling(_grams * (_temperature - DrainArm.CooledDown) / (DrainArm.CooledDown - RoomTemperature) / Rounding) * Rounding);

    // Alles abgegossen, bis auf den Rest, den das Sieb nicht erreicht. Zurück kommt, wie viel es war.
    public decimal Drain()
    {
        var drained = Math.Max(0, Math.Round((_liquid - DrainArm.LeftInPot) / Rounding) * Rounding);
        _grams -= drained;
        _liquid -= drained;
        return (decimal)drained;
    }
}
