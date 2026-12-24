using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Jobs;
using SmartHomeAutomation.Kitchen.Contracts.Runs;

namespace SmartHomeAutomation.Api.HomeAssistant;

// Was Home Assistant über Vorrat und Küche weiß. Neuer Sensor = neue Methode und eine Zeile in GetAllAsync.
// "text" ist überall fertig formatiert, damit man es in Home Assistant direkt als Benachrichtigung schicken kann.
// Übersetzt wird nur "text" (Sprache: Einstellung Language). Namen und Werte wie "wartet" bleiben, daran hängen Automationen.
internal sealed class HomeAssistantSensors(
    IStockService stock, IProductCatalog catalog, IShoppingListService shoppingList, IJobService jobs, IKitchenRunner kitchen)
{
    private const int ExpiringSoonDays = 3;   // wie die gelbe Markierung auf der Bestand-Seite

    public async Task<IReadOnlyList<HomeAssistantSensor>> GetAllAsync(CancellationToken ct = default)
    {
        var allJobs = await jobs.GetAllAsync(ct);
        return
        [
            await ShoppingListAsync(ct),
            await ExpiringAsync(ct),
            await BelowMinimumAsync(ct),
            RunningJob(allJobs),
            NextJob(allJobs),
            KitchenStatus(),
        ];
    }

    private async Task<HomeAssistantSensor> ShoppingListAsync(CancellationToken ct)
    {
        var open = (await shoppingList.GetAsync(ct)).Where(i => !i.IsDone).ToList();
        return List("shopping_list", "Einkaufsliste", "mdi:cart",
            open.Select(i => i is { Amount: { } amount, Unit: { } unit } ? $"{Format(amount, unit)} {i.Text}" : i.Text));
    }

    private async Task<HomeAssistantSensor> ExpiringAsync(CancellationToken ct)
    {
        var limit = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(ExpiringSoonDays);
        var expiring = (await stock.GetAllAsync(ct: ct)).Where(e => e.BestBefore <= limit).ToList();
        var products = await catalog.GetByIdsAsync(expiring.Select(e => e.ProductId), ct);

        return List("expiring", "Bald ablaufend", "mdi:clock-alert-outline",
            expiring.Select(e => T($"{Format(e.Amount, e.Unit)} {products[e.ProductId].Name} ({e.BestBefore:dd.MM.})")));
    }

    private async Task<HomeAssistantSensor> BelowMinimumAsync(CancellationToken ct)
    {
        var watched = (await catalog.GetAllAsync(ct: ct)).Where(p => p.MinimumStock is not null).ToList();
        var free = await stock.GetFreeAmountsAsync(watched.Select(p => p.Id), ct);

        return List("below_minimum", "Unter Mindestbestand", "mdi:package-variant-closed-minus",
            watched
                .Where(p => free[p.Id] < p.MinimumStock)
                .Select(p => T($"{p.Name}: {Format(free[p.Id], p.DefaultUnit)} von {Format(p.MinimumStock!.Value, p.DefaultUnit)}")));
    }

    private static HomeAssistantSensor RunningJob(IReadOnlyList<JobSummaryDto> jobs)
    {
        var running = jobs.Where(j => j.Status == JobStatus.Running).Select(j => j.Name).ToList();
        return List("running_job", "Laufende Jobs", "mdi:pot-steam", running);
    }

    // device_class timestamp: Home Assistant zeigt "in 2 Stunden" an und kann Automationen danach auslösen.
    private static HomeAssistantSensor NextJob(IReadOnlyList<JobSummaryDto> jobs)
    {
        var next = jobs.Where(j => j.Status == JobStatus.Pending && j.DueDate >= DateTime.UtcNow).MinBy(j => j.DueDate);
        return new HomeAssistantSensor("next_job", "Geplanter Job", "mdi:calendar-clock",
            next?.DueDate, new { text = next?.Name }, DeviceClass: "timestamp");
    }

    // Für "Die Küche braucht dich": Automation auf den Wert "wartet" oder "Störung", text sagt, was zu tun ist.
    private HomeAssistantSensor KitchenStatus()
    {
        var run = kitchen.Current;
        var state = run?.Status switch
        {
            RunStatus.Cooking => "kocht",
            RunStatus.WaitingForPerson => "wartet",
            RunStatus.Faulted => "Störung",
            _ => "aus"
        };
        return new HomeAssistantSensor("cooking", "Kochen", "mdi:robot-industrial", state, new { job = run?.JobName, text = run?.Message });
    }

    // Die Zahl als Hauptwert, die Einträge als Liste und als fertiger Text.
    private static HomeAssistantSensor List(string id, string name, string icon, IEnumerable<string> entries)
    {
        var items = entries.ToList();
        return new HomeAssistantSensor(id, name, icon, items.Count, new { items, text = string.Join("\n", items) });
    }

    private static string Format(decimal amount, MeasuringUnit unit) => $"{amount:0.###} {unit.ToLabel()}";
}
