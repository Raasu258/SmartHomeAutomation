namespace SmartHomeAutomation.Simulator.Model;

// Die Dose, in der eine Zutat vom Schrank zum Topf fährt.
internal sealed class Box(Guid storageId, double grams, double temperature, (double X, double Z) position)
{
    public Guid StorageId => storageId;
    public double Temperature => temperature;
    public double Grams { get; set; } = grams;
    public (double X, double Z) Position { get; set; } = position;
    public bool IsTipping { get; set; }
}
