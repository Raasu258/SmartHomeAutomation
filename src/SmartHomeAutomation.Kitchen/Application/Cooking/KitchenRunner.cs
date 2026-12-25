using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Application.Services;
using SmartHomeAutomation.Kitchen.Contracts.Runs;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Application.Cooking;

// Arbeitet die Schritte eines Jobs ab. Lebt so lange wie die Api (Singleton).
//
// Jeder Schritt fängt an, sobald nichts mehr läuft, was vor ihm in der Liste steht und dasselbe braucht
// (PlannedStep.MustWaitFor). Bei einem Topf ist das immer einer nach dem anderen, bei zweien kocht der eine, während das Band
// für den anderen etwas holt.
//
// Grundsatz: nie raten. Geht etwas schief, wartet alles, was davon abhängt, und die Küche fragt. Ein anderer Topf darf fertig
// werden: Milch, die auf ein klemmendes Band wartet, brennt an.
//
// Der Stand liegt nur im Speicher. Startet die Api mitten im Kochen neu, weiß niemand mehr sicher, was im Topf ist. Die
// Stationen schalten dann von selbst ab (StationTopics.ControllerStatus), und der Job wird von Hand beendet.
internal sealed class KitchenRunner(
    IServiceScopeFactory scopes, IStationGateway gateway, KitchenClock clock, ILogger<KitchenRunner> logger)
    : IKitchenRunner, IAsyncDisposable
{
    // Reicht für Dosieren, Rühren und Fahren. Heizen bekommt mehr, zusätzlich zur Haltezeit.
    private static readonly TimeSpan WorkLimit = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan HeatUpLimit = TimeSpan.FromMinutes(45);
    private static readonly TimeSpan TestLimit = TimeSpan.FromSeconds(50);   // der Browser wartet so lange auf die Antwort, nginx höchstens 60 s

    private readonly SemaphoreSlim _starting = new(1, 1);   // zwei Handys drücken gleichzeitig auf Start
    private KitchenRun? _run;
    private CancellationTokenSource _stop = new();
    private Task _cooking = Task.CompletedTask;

    public RunDto? Current => _run?.ToDto();
    public bool IsActive => _run?.IsActive ?? false;
    public bool IsCooking(Guid jobId) => _run is { IsActive: true, IsTest: false } run && run.JobId == jobId;

    public Task<RunDto?> StartAsync(Guid jobId, bool isTest = false, CancellationToken ct = default) =>
        StartAsync(async services =>
        {
            if (await services.GetRequiredService<RunPreparation>().PrepareAsync(jobId, isTest, ct) is not { } run)
                return null;

            // Reserviert die Zutaten. Lehnt ab, wenn etwas fehlt oder der Job schon lief. Dann ist noch nichts passiert.
            return isTest || await services.GetRequiredService<IJobService>().StartAsync(jobId, ct) is not null ? run : null;
        }, ct);

    public async Task<RunDto> StartCleaningAsync(CancellationToken ct = default) =>
        (await StartAsync(async services => await services.GetRequiredService<RunPreparation>().PrepareCleaningAsync(ct), ct))!;

    public Task<RunDto?> StartDemoAsync(StartDemoRequest request, IReadOnlyDictionary<string, Guid> sampleProducts, CancellationToken ct = default) =>
        StartAsync(services => services.GetRequiredService<RunPreparation>().PrepareDemoAsync(request, sampleProducts, ct), ct);

    private async Task<RunDto?> StartAsync(Func<IServiceProvider, Task<KitchenRun?>> prepare, CancellationToken ct)
    {
        await _starting.WaitAsync(ct);
        try
        {
            if (IsActive)
                throw new ConflictException(Current!.IsCleaning ? T("Die Küche räumt gerade auf.") : T($"Die Küche kocht gerade '{Current.JobName}'."));

            await using var scope = scopes.CreateAsyncScope();
            if (await prepare(scope.ServiceProvider) is not { } run)
                return null;

            _stop.Dispose();
            _stop = new CancellationTokenSource();
            _run = run;
            var stopToken = _stop.Token;
            _cooking = Task.Run(() => CookAsync(run, stopToken), CancellationToken.None);   // läuft nach dem Request weiter
            return run.ToDto();
        }
        finally
        {
            _starting.Release();
        }
    }

    // Drückt jemand währenddessen auf Start, geht es danach los. Not-Aus beendet auch den Test.
    public async Task<StationResult> TestAsync(Guid stationId, StationCommand command, CancellationToken ct = default)
    {
        if (!await _starting.WaitAsync(TimeSpan.Zero, ct))
            throw new ConflictException(T("Es wird gerade schon etwas getestet oder gestartet."));
        try
        {
            if (IsActive)
                throw new ConflictException(T("Während gekocht wird, lässt sich nichts testen."));
            return await ExecuteAsync(stationId, command, ct);
        }
        finally
        {
            _starting.Release();
        }
    }

    public RunDto Decide(RunDecisionRequest request)
    {
        var run = _run ?? throw new ConflictException(T("Es wird gerade nichts gekocht."));
        run.Decide(request.Step, request.Decision);
        return run.ToDto();
    }

    public async Task StopAsync(CancellationToken ct = default)
    {
        await _stop.CancelAsync();
        await gateway.StopAllAsync(ct);

        // Noch einmal, wenn sicher nichts mehr nachkommt: Der letzte Befehl könnte das erste Stop knapp überholt haben.
        await _cooking.WaitAsync(ct);
        await gateway.StopAllAsync(ct);
    }

    private async Task CookAsync(KitchenRun run, CancellationToken ct)
    {
        try
        {
            await RunStepsAsync(run, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            run.End(RunStatus.Stopped, () => run.IsTest
                ? T("Probelauf gestoppt.")
                : run.JobId is null ? T("Aufräumen gestoppt.")
                : T("Gestoppt. Den Job auf seiner Seite abbrechen und eintragen, was verloren ist."));
            return;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Kochen von Job {JobId} abgebrochen (leer = Demo oder Aufräumen).", run.JobId);
            await TryAsync(() => gateway.StopAllAsync(CancellationToken.None));
            run.End(RunStatus.Stopped, () => T("Unerwarteter Fehler, alle Stationen sind aus. Einzelheiten stehen im Log der Api."));
            return;
        }

        if (run.IsTest)
        {
            run.End(RunStatus.Finished, () => T("Probelauf geschafft. Der echte Bestand ist unverändert."));
            return;
        }
        if (run.JobId is not { } jobId)
        {
            run.End(RunStatus.Finished, () => T("Alles ist sauber und an seinem Platz."));
            return;
        }

        // Erst beenden, dann abbuchen: Solange gekocht wird, lässt der JobService niemanden den Job abschließen.
        run.End(RunStatus.Finished);
        var booked = await TryAsync(async () =>
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IJobService>().CompleteAsync(jobId, CancellationToken.None);
        });
        if (!booked)
            run.End(RunStatus.Finished, () => T("Fertig gekocht, aber das Abbuchen ging schief. Den Job auf seiner Seite abschließen."));
    }

    private async Task RunStepsAsync(KitchenRun run, CancellationToken ct)
    {
        // Ein unerwarteter Fehler an einem Topf hält auch die anderen an.
        using var failed = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var tasks = new Task[run.Steps.Count];   // Array statt Liste: Die ersten Schritte laufen schon, während hier noch weitere dazukommen
        var begun = run.Steps.Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).ToList();
        foreach (var (index, step) in run.Steps.Index())
        {
            var before = tasks.Take(index).Where((_, i) => step.MustWaitFor(run.Steps[i])).ToList();
            tasks[index] = RunStepAsync(index, step, before);
        }

        // Task.WhenEach liefert sie, wie sie fertig werden. Der erste Fehler ist der Grund, alles danach nur seine Folge.
        await foreach (var task in Task.WhenEach(tasks))
        {
            if (task.IsCompletedSuccessfully)
                continue;
            await failed.CancelAsync();
            await Task.WhenAll(tasks).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);   // warten, bis wirklich nichts mehr läuft
            await task;   // wirft
        }

        async Task RunStepAsync(int index, PlannedStep step, IReadOnlyList<Task> before)
        {
            await Task.WhenAll(before);
            if (step.Headstart is { } headstart)
                await WaitForHeadstartAsync(headstart);
            run.Begin(index);
            begun[index].SetResult();
            await CompleteAsync(run, index, step, failed.Token);
            if (step.After.Count > 0)
                await RememberVesselsAsync(step.After);
            if (step.Container is var (storage, product, isOut))
                await ChangeContentsAsync(contents => contents.MarkContainerAsync(storage, product, isOut));
            run.Finish(index);
        }

        // Bis kurz vor dem geschätzten Ende. Ist der andere Schritt früher fertig, geht es sofort los.
        async Task WaitForHeadstartAsync(Headstart headstart)
        {
            var other = run.Steps.Index().First(s => ReferenceEquals(s.Item, headstart.Of)).Index;
            await Task.WhenAny(begun[other].Task, tasks[other]);
            var pause = headstart.Of.Estimate - headstart.Lead;
            if (pause <= TimeSpan.Zero)
                return;
            using var over = CancellationTokenSource.CreateLinkedTokenSource(failed.Token);
            await Task.WhenAny(clock.DelayAsync(pause, over.Token), tasks[other]);
            await over.CancelAsync();
            failed.Token.ThrowIfCancellationRequested();
        }
    }

    // Kommt erst zurück, wenn der Schritt erledigt ist: von der Station, nach einer Wiederholung oder von Hand.
    private async Task CompleteAsync(KitchenRun run, int index, PlannedStep step, CancellationToken ct)
    {
        while (true)
        {
            switch (step)
            {
                case AskPerson ask:
                    await run.AskAsync(index, isFault: false, step.GetText, canRetry: false, ct);
                    foreach (var place in gateway.IsConnected ? ask.Cleared : [])
                        await TryAsync(() => gateway.SendAsync(ask.Cleared[^1], StationCommand.New(StationAction.Clear, fromStationId: place), ct));
                    return;
                case WaitTime wait:
                    await clock.DelayAsync(wait.Duration, ct);
                    return;
                case UseStation work:
                    var result = await ExecuteAsync(work.StationId, work.Command, ct);
                    var taken = result.Succeeded ? work.Takes?.Amount : result.Dosed;   // auch nach einer Störung fehlt, was schon im Topf ist
                    if (work.Takes is { } takes && taken > 0 && !run.IsDemo)   // die Demo soll man beliebig oft ansehen können
                        await ChangeContentsAsync(contents => contents.TakeAsync(takes.StationId, takes.ProductId, taken.Value));
                    if (result.Succeeded)
                        return;

                    var retry = PlanRetry(work, result);
                    if (await run.AskAsync(index, isFault: true, () => Explain(result, canRetry: retry is not null), canRetry: retry is not null, ct) == RunDecision.Done)
                        return;
                    step = retry!;   // Retry nimmt KitchenRun nur an, wenn es ein retry gibt
                    break;
                default:
                    throw new InvalidOperationException($"Unbekannter Schritt {step.GetType().Name}.");
            }
        }
    }

    // Das Gerät hat etwas herausgegeben, also ist jetzt weniger darin.
    private Task<bool> ChangeContentsAsync(Func<IStorageContentService, Task> change) => TryAsync(async () =>
    {
        await using var scope = scopes.CreateAsyncScope();
        await change(scope.ServiceProvider.GetRequiredService<IStorageContentService>());
    });

    // Der Schritt ist geschafft, von einer Station oder von Hand. Ab jetzt stehen Töpfe und Dosen dort, wo der Plan es sagt.
    private Task<bool> RememberVesselsAsync(IReadOnlyList<VesselState> vessels) => TryAsync(async () =>
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<VesselService>().ApplyAsync(vessels, CancellationToken.None);
    });

    // Stationen melden Fehler auf Deutsch, übersetzt wird erst hier.
    private static string Explain(StationResult result, bool canRetry)
    {
        var error = result.Error is null ? T("Unbekannter Fehler.") : T(result.Error);
        return canRetry ? error : $"{error} {T("Wie viel schon im Topf ist, ist unbekannt. Nachsehen und den Schritt von Hand beenden.")}";
    }

    // Dosieren darf man nur fortsetzen, wenn die Station sagt, wie viel schon drin ist. Sonst wäre das Essen versalzen.
    // Alles andere schadet doppelt nicht.
    private static UseStation? PlanRetry(UseStation work, StationResult result)
    {
        var again = work.Command with { Id = Guid.CreateVersion7() };   // dieselbe Id würde die Station ignorieren
        if (work.Command.Action == StationAction.Dose)
        {
            if (result.Dosed is not { } dosed || dosed >= work.Command.Amount)
                return null;
            again = again with { Amount = work.Command.Amount - dosed };
        }
        return work with { Command = again };
    }

    private async Task<StationResult> ExecuteAsync(Guid stationId, StationCommand command, CancellationToken ct)
    {
        var limit = command.Action switch
        {
            StationAction.Heat => HeatUpLimit + TimeSpan.FromSeconds(command.Seconds ?? 0),
            StationAction.Test => TestLimit,
            _ => WorkLimit
        };

        using var finished = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var working = gateway.ExecuteAsync(stationId, command, finished.Token);
        var first = await Task.WhenAny(working, clock.DelayAsync(limit, finished.Token));
        await finished.CancelAsync();   // beendet den, der noch läuft
        ct.ThrowIfCancellationRequested();

        var result = first == working
            ? await working
            : new StationResult(command.Id, false, Mark("Die Zeit ist um, und die Station ist immer noch nicht fertig."));

        // Auch wenn die Station selbst einen Fehler meldet: sicherstellen, dass sie wirklich aus ist.
        if (!result.Succeeded)
            await TryAsync(() => gateway.SendAsync(stationId, StationCommand.New(StationAction.Stop), ct));
        return result;
    }

    private async Task<bool> TryAsync(Func<Task> action)
    {
        try
        {
            await action();
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Küche: Aktion fehlgeschlagen.");
            return false;
        }
    }

    // Beim Beenden der Api. Die Stationen schalten selbst ab, sobald die Api "offline" ist.
    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _cooking;
        _stop.Dispose();
        _starting.Dispose();
    }
}
