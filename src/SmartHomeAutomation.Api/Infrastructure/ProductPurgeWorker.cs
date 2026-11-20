using SmartHomeAutomation.Inventory.Application.Contracts;

namespace SmartHomeAutomation.Api.Infrastructure;

// Löscht zum Löschen vorgemerkte Produkte endgültig, sobald sie weder Bestand haben noch in einem Rezept stecken.
// Periodisch statt als Trigger im StockService: Ein Produkt wird auch frei, wenn das letzte Rezept gelöscht wird,
// das es nutzt. Diesen Fall sähe ein Trigger im Bestand nie.
internal sealed class ProductPurgeWorker(IServiceScopeFactory scopes, ILogger<ProductPurgeWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        // do/while: einmal direkt beim Start, danach im Takt.
        do
        {
            try
            {
                // Der Worker ist ein Singleton, DbContext und Services sind scoped. Deshalb pro Durchlauf ein eigener Scope.
                await using var scope = scopes.CreateAsyncScope();
                var catalog = scope.ServiceProvider.GetRequiredService<IProductCatalog>();

                var deleted = await catalog.PurgePendingDeletionsAsync(stoppingToken);
                if (deleted > 0)
                    logger.LogInformation("{Count} vorgemerkte Produkte endgültig gelöscht.", deleted);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Eine unbehandelte Exception in einem BackgroundService beendet die ganze API.
                // Ist die DB kurz weg, reicht der nächste Takt.
                logger.LogError(ex, "Aufräumen vorgemerkter Produkte fehlgeschlagen.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
