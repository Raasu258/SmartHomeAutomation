using System.Diagnostics;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Die Uhr der Küche. Mit simulierten Stationen darf sie schneller laufen (Speed 60: eine Minute dauert eine Sekunde).
// Nur im Speicher: Nach einem Neustart läuft sie wieder normal, das ist die sichere Seite.
internal sealed class KitchenClock
{
    public const int MaxSpeed = 600;

    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(100);
    private int _speed = 1;

    public int Speed
    {
        get => _speed;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaxSpeed);
            _speed = value;
        }
    }

    // In kleinen Stücken, damit eine Änderung der Geschwindigkeit sofort wirkt.
    public async Task DelayAsync(TimeSpan duration, CancellationToken ct)
    {
        while (duration > TimeSpan.Zero)
        {
            var started = Stopwatch.GetTimestamp();
            var speed = Speed;
            await Task.Delay(duration / speed < Tick ? duration / speed : Tick, ct);
            duration -= Stopwatch.GetElapsedTime(started) * speed;
        }
    }
}
