using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Die Dose, in der eine Zutat vom Schrank zum Topf fährt.
internal sealed class Box(double grams, double temperature) : Cargo
{
    public double Temperature => temperature;
    public double Grams { get; set; } = grams;   // Inhalt
    public bool IsTipping { get; set; }
    public override double Kilograms => (Weight.Box + Grams) / 1000;
}
