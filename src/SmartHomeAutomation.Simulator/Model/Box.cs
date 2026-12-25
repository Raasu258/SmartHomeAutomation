using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Die Dose, in der eine Zutat vom Schrank zum Topf fährt. Mit productId ist es keine Dose, sondern der Behälter dieser Zutat, der
// danach zurück in sein Fach kommt.
internal sealed class Box(double grams, double temperature, Guid? productId = null) : Cargo
{
    public double Temperature => temperature;
    public double Grams { get; set; } = grams;   // Inhalt
    public Guid? ProductId => productId;
    public double? ToPour { get; set; }          // Gramm, die der Greifer davon noch ausschütten soll. null = hat ihn noch nicht
    public double Tilt { get; set; }             // so schräg hält ihn der Greifer, Grad
    public bool IsTipping { get; set; }
    public override double Kilograms => (Weight.Box + Grams) / 1000;
}
