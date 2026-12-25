using SmartHomeAutomation.Kitchen.Application.Cooking;
using SmartHomeAutomation.Kitchen.Contracts.Runs;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Tests.Application;

public class KitchenRunTests
{
    private readonly KitchenRun _run = new(Guid.NewGuid(), "Abendessen", [new AskPerson(new(), () => "Salzen"), new AskPerson(new(), () => "Umrühren")]);

    [Fact]
    public async Task Decision_ReachesTheWaitingCook()
    {
        var asking = _run.AskAsync(step: 0, isFault: false, () => "Salzen", canRetry: false, CancellationToken.None);
        Assert.Equal((RunStatus.WaitingForPerson, "Salzen"), (_run.ToDto().Status, Assert.Single(_run.ToDto().Questions).Message));

        _run.Decide(step: 0, RunDecision.Done);

        Assert.Equal(RunDecision.Done, await asking);
        Assert.Equal(RunStatus.Cooking, _run.ToDto().Status);
    }

    // Doppelklick auf "Erledigt": Der zweite Klick darf nicht den nächsten Schritt bestätigen.
    [Fact]
    public void DecisionForAnOlderStep_IsRejected()
    {
        _ = _run.AskAsync(step: 0, isFault: false, () => "Salzen", canRetry: false, CancellationToken.None);
        _run.Decide(step: 0, RunDecision.Done);
        _run.Finish(0);
        _ = _run.AskAsync(step: 1, isFault: false, () => "Umrühren", canRetry: false, CancellationToken.None);

        Assert.Throws<ConflictException>(() => _run.Decide(step: 0, RunDecision.Done));
        Assert.Equal(RunStatus.WaitingForPerson, _run.ToDto().Status);
    }

    // An einem Topf klemmt etwas, am anderen ist etwas zu tun. Beides steht da, und jede Antwort trifft die richtige Frage.
    [Fact]
    public async Task TwoPots_CanAskAtTheSameTime()
    {
        var fault = _run.AskAsync(step: 0, isFault: true, () => "Herd klemmt", canRetry: true, CancellationToken.None);
        var stir = _run.AskAsync(step: 1, isFault: false, () => "Umrühren", canRetry: false, CancellationToken.None);
        Assert.Equal(RunStatus.Faulted, _run.ToDto().Status);
        Assert.Equal([(0, true), (1, false)], _run.ToDto().Questions.Select(q => (q.Step, q.IsFault)));

        _run.Decide(step: 1, RunDecision.Done);

        Assert.Equal(RunDecision.Done, await stir);
        Assert.False(fault.IsCompleted);
        Assert.Equal(RunStatus.Faulted, _run.ToDto().Status);
        _run.Decide(step: 0, RunDecision.Retry);
        Assert.Equal(RunDecision.Retry, await fault);
        Assert.Equal(RunStatus.Cooking, _run.ToDto().Status);
    }

    [Fact]
    public void Retry_OnlyWhenAllowed()
    {
        _ = _run.AskAsync(step: 0, isFault: true, () => "Station weg", canRetry: false, CancellationToken.None);

        Assert.Throws<ConflictException>(() => _run.Decide(step: 0, RunDecision.Retry));
    }

    [Fact]
    public void NothingToDecide_WhileCookingOrAfterTheEnd()
    {
        Assert.Throws<ConflictException>(() => _run.Decide(step: 0, RunDecision.Done));

        _ = _run.AskAsync(step: 0, isFault: false, () => "Salzen", canRetry: false, CancellationToken.None);
        _run.End(RunStatus.Stopped);

        Assert.False(_run.IsActive);
        Assert.Throws<ConflictException>(() => _run.Decide(step: 0, RunDecision.Done));
    }
}
