namespace SmartHomeAutomation.Simulator.Model;

// Handgriffe, die nacheinander ablaufen: hinfahren → greifen → zurück. So lässt sich ein langer Ablauf von oben nach unten lesen.
internal sealed class MoveList
{
    private readonly Queue<Func<TimeSpan, bool>> _moves = [];   // true = dieser Handgriff ist fertig

    public bool IsDone => _moves.Count == 0;

    public void Clear() => _moves.Clear();

    public void Then(Func<TimeSpan, bool> move) => _moves.Enqueue(move);

    public void ThenDo(Action action) => Then(_ =>
    {
        action();
        return true;
    });

    public void Advance(TimeSpan time)
    {
        if (_moves.TryPeek(out var move) && move(time))
            _moves.Dequeue();
    }
}
