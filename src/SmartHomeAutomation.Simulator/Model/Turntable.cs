using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Der Teller des Gewürzkarussells (siehe Carousel). Bleibt nach einer Störung dort stehen, wo er war.
internal sealed class Turntable
{
    public double Position { get; private set; } = 1;
    public bool IsMoving { get; private set; }
    public bool IsForward { get; private set; }

    public void Stop() => IsMoving = false;

    // Dreht den Platz nach vorne. true = er ist da.
    public bool MoveTo(int place, int places, TimeSpan time)
    {
        var distance = Carousel.Distance(Position, place, places);
        var step = Carousel.Speed / Carousel.SpiceSpacing * time.TotalSeconds;
        IsMoving = Math.Abs(distance) > step;
        if (!IsMoving)
        {
            Position = place;
            return true;
        }
        IsForward = distance > 0;
        Position = Wrap(Position + Math.Sign(distance) * step, places);
        return false;
    }

    // Nach dem letzten Platz kommt wieder der erste.
    private static double Wrap(double position, int places) => ((position - 1) % places + places) % places + 1;
}
