using SmartHomeAutomation.Kitchen.Contracts.Runs;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Zustand eines laufenden Jobs. Mehrere Seiten greifen gleichzeitig darauf zu, deshalb das Lock: der KitchenRunner arbeitet
// die Schritte ab (bei mehreren Töpfen mehrere auf einmal), und Requests lesen den Stand oder schicken eine Entscheidung.
internal sealed class KitchenRun(Guid? jobId, string jobName, IReadOnlyList<PlannedStep> steps, bool isTest = false)
{
    // Message ist eine Funktion aus demselben Grund wie der Text bei PlannedStep.
    private sealed record Question(bool IsFault, Func<string> Message, bool CanRetry, TaskCompletionSource<RunDecision> Decision);

    private readonly Lock _lock = new();
    private readonly DateTime _startedAt = DateTime.UtcNow;
    private readonly RunStepState[] _states = new RunStepState[steps.Count];
    private readonly SortedDictionary<int, Question> _questions = [];   // Schritt → worauf er wartet

    private RunStatus? _end;            // null = läuft noch
    private Func<string>? _endMessage;

    public Guid? JobId => jobId;   // null = Demo oder Aufräumen
    public bool IsTest => isTest;
    public bool IsDemo => isTest && jobId is null;
    public IReadOnlyList<PlannedStep> Steps => steps;

    public bool IsActive
    {
        get { lock (_lock) return _end is null; }
    }

    public void Begin(int step) => SetState(step, RunStepState.Active);
    public void Finish(int step) => SetState(step, RunStepState.Done);

    private void SetState(int step, RunStepState state)
    {
        lock (_lock)
            _states[step] = state;
    }

    // Dieser Schritt hält an, bis der Nutzer sich entschieden hat. Schritte an anderen Töpfen laufen weiter.
    public async Task<RunDecision> AskAsync(int step, bool isFault, Func<string> message, bool canRetry, CancellationToken ct)
    {
        // RunContinuationsAsynchronously: Sonst liefe das Kochen im Request des Nutzers weiter.
        var decision = new TaskCompletionSource<RunDecision>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_lock)
            _questions[step] = new Question(isFault, message, canRetry, decision);
        return await decision.Task.WaitAsync(ct);
    }

    public void Decide(int step, RunDecision decision)
    {
        EnumGuard.ThrowIfUndefined(decision);
        lock (_lock)
        {
            if (_end is not null || !_questions.TryGetValue(step, out var question))
                throw new ConflictException(T("Die Küche ist schon weiter."));
            if (decision == RunDecision.Retry && !question.CanRetry)
                throw new ConflictException(T("Dieser Schritt lässt sich nicht wiederholen."));

            _questions.Remove(step);
            question.Decision.SetResult(decision);
        }
    }

    public void End(RunStatus status, Func<string>? message = null)
    {
        lock (_lock)
        {
            _questions.Clear();
            (_end, _endMessage) = (status, message);
        }
    }

    public RunDto ToDto()
    {
        lock (_lock)
        {
            var status = _end
                ?? (_questions.Values.Any(q => q.IsFault) ? RunStatus.Faulted
                    : _questions.Count > 0 ? RunStatus.WaitingForPerson
                    : RunStatus.Cooking);
            return new RunDto(jobId, jobName, _startedAt, status,
                steps.Select((step, i) => step.ToDto(_states[i])).ToList(),
                _questions.Select(q => new RunQuestionDto(q.Key, q.Value.IsFault, q.Value.Message(), q.Value.CanRetry)).ToList(),
                _endMessage?.Invoke(), isTest);
        }
    }
}
