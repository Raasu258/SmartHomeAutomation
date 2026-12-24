using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Die Schiene mit den Fächern in einem Schrank (siehe Carousel). Bleibt nach einer Störung dort stehen, wo sie war.
internal sealed class Rail(double spacing = Carousel.Spacing)
{
    public double Position { get; private set; } = 1;
    public bool IsMoving { get; private set; }
    public bool IsForward { get; private set; }

    public void Stop() => IsMoving = false;

    // Fährt das Fach Richtung Luke. true = es ist da.
    public bool MoveTo(int place, int places, TimeSpan time)
    {
        var distance = Carousel.Distance(Position, place, places);
        var step = Carousel.Speed / spacing * time.TotalSeconds;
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

    // Nach dem letzten Fach kommt wieder das erste.
    private static double Wrap(double position, int places) => ((position - 1) % places + places) % places + 1;
}
