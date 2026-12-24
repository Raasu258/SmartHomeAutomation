using SmartHomeAutomation.Kitchen.Application.Cooking;
using SmartHomeAutomation.Kitchen.Contracts.Runs;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Tests.Application;

public class KitchenRunTests
{
    private readonly KitchenRun _run = new(Guid.NewGuid(), "Abendessen", [new AskPerson(new("Nudeln"), () => "Salzen"), new AskPerson(new("Nudeln"), () => "Umrühren")]);

    [Fact]
    public async Task Decision_ReachesTheWaitingCook()
    {
        var asking = _run.AskAsync(RunStatus.WaitingForPerson, () => "Salzen", canRetry: false, CancellationToken.None);
        Assert.Equal((RunStatus.WaitingForPerson, "Salzen"), (_run.ToDto().Status, _run.ToDto().Message));

        _run.Decide(step: 0, RunDecision.Done);

        Assert.Equal(RunDecision.Done, await asking);
        Assert.Equal(RunStatus.Cooking, _run.ToDto().Status);
    }

    // Doppelklick auf "Erledigt": Der zweite Klick darf nicht den nächsten Schritt bestätigen.
    [Fact]
    public void DecisionForAnOlderStep_IsRejected()
    {
        _ = _run.AskAsync(RunStatus.WaitingForPerson, () => "Salzen", canRetry: false, CancellationToken.None);
        _run.Decide(step: 0, RunDecision.Done);
        _run.Advance();
        _ = _run.AskAsync(RunStatus.WaitingForPerson, () => "Umrühren", canRetry: false, CancellationToken.None);

        Assert.Throws<ConflictException>(() => _run.Decide(step: 0, RunDecision.Done));
        Assert.Equal(RunStatus.WaitingForPerson, _run.ToDto().Status);
    }

    [Fact]
    public void Retry_OnlyWhenAllowed()
    {
        _ = _run.AskAsync(RunStatus.Faulted, () => "Station weg", canRetry: false, CancellationToken.None);

        Assert.Throws<ConflictException>(() => _run.Decide(step: 0, RunDecision.Retry));
    }

    [Fact]
    public void NothingToDecide_WhileCookingOrAfterTheEnd()
    {
        Assert.Throws<ConflictException>(() => _run.Decide(step: 0, RunDecision.Done));

        _ = _run.AskAsync(RunStatus.WaitingForPerson, () => "Salzen", canRetry: false, CancellationToken.None);
        _run.End(RunStatus.Stopped);

        Assert.False(_run.IsActive);
        Assert.Throws<ConflictException>(() => _run.Decide(step: 0, RunDecision.Done));
    }
}
