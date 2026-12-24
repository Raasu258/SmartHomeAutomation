using SmartHomeAutomation.Kitchen.Contracts.Runs;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Zustand eines laufenden Jobs. Zwei Seiten greifen gleichzeitig darauf zu, deshalb das Lock:
// der KitchenRunner arbeitet die Schritte ab, und Requests lesen den Stand oder schicken eine Entscheidung.
internal sealed class KitchenRun(Guid jobId, string jobName, IReadOnlyList<PlannedStep> steps)
{
    private readonly Lock _lock = new();
    private readonly DateTime _startedAt = DateTime.UtcNow;
    private readonly List<RunStepDto> _steps =
        steps.Select(s => new RunStepDto(s.RecipeName, s.Text, (s as UseStation)?.StationId)).ToList();

    private int _current;
    private RunStatus _status = RunStatus.Cooking;
    private string? _message;
    private bool _canRetry;
    private TaskCompletionSource<RunDecision>? _decision;   // gesetzt, solange auf den Nutzer gewartet wird

    public Guid JobId => jobId;
    public IReadOnlyList<PlannedStep> Steps => steps;

    public bool IsActive
    {
        get { lock (_lock) return IsActiveUnlocked; }
    }

    private bool IsActiveUnlocked => _status is RunStatus.Cooking or RunStatus.WaitingForPerson or RunStatus.Faulted;

    public void Advance()
    {
        lock (_lock)
            _current++;
    }

    // Hält an, bis der Nutzer sich entschieden hat.
    public async Task<RunDecision> AskAsync(RunStatus status, string message, bool canRetry, CancellationToken ct)
    {
        TaskCompletionSource<RunDecision> decision;
        lock (_lock)
        {
            // RunContinuationsAsynchronously: Sonst liefe das Kochen im Request des Nutzers weiter.
            decision = _decision = new TaskCompletionSource<RunDecision>(TaskCreationOptions.RunContinuationsAsynchronously);
            (_status, _message, _canRetry) = (status, message, canRetry);
        }
        return await decision.Task.WaitAsync(ct);
    }

    public void Decide(int step, RunDecision decision)
    {
        EnumGuard.ThrowIfUndefined(decision);
        lock (_lock)
        {
            if (_decision is null || !IsActiveUnlocked || step != _current)
                throw new ConflictException("Die Küche ist schon weiter.");
            if (decision == RunDecision.Retry && !_canRetry)
                throw new ConflictException("Dieser Schritt lässt sich nicht wiederholen.");

            _decision.SetResult(decision);
            _decision = null;
            (_status, _message, _canRetry) = (RunStatus.Cooking, null, false);
        }
    }

    public void End(RunStatus status, string? message = null)
    {
        lock (_lock)
        {
            _decision = null;
            (_status, _message, _canRetry) = (status, message, false);
        }
    }

    public RunDto ToDto()
    {
        lock (_lock)
            return new RunDto(jobId, jobName, _startedAt, _status, _current, _steps, _message, _canRetry);
    }
}
