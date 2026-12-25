using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Kitchen.Contracts.Jobs;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Domain.Entities;

internal sealed class Job
{
    public const int MaxNameLength = 200;
    public const int MaxDescriptionLength = 500;

    private readonly List<JobItem> _items = [];

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public DateTime DueDate { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public JobStatus Status { get; private set; } = JobStatus.Pending;
    public IReadOnlyList<JobItem> Items => _items;

    // Summe der Rezept-Kochzeiten. Portionen skalieren die Zeit bewusst nicht:
    // Doppelt so viel Nudeln kochen dauert nicht doppelt so lange.
    // Voraussetzung: Items inkl. Recipe und dessen CookingSteps wurden geladen.
    public TimeSpan EstimatedDuration =>
        _items.Aggregate(TimeSpan.Zero, (total, item) => total + item.Recipe.CookingTime);

    // Was alle Rezepte zusammen brauchen. Ein Produkt kann mehrfach vorkommen.
    // Voraussetzung: Items inkl. Recipe und dessen Ingredients wurden geladen.
    public IReadOnlyList<ProductAmount> RequiredIngredients() =>
        _items.SelectMany(i => i.Recipe.IngredientsFor(i.Servings)).ToList();

    private Job() { }  // für EF Core

    public Job(string name, DateTime dueDate, string? description = null)
    {
        Id = Guid.CreateVersion7();
        CreatedAt = DateTime.UtcNow;
        Rename(name);
        Reschedule(dueDate);
        ChangeDescription(description);
    }

    // Der Job kennt nur seinen Status. Reservieren und Abbuchen macht der JobService zusammen mit dem Inventory.
    public void Start() => ChangeStatus(JobStatus.Running);
    public void Complete() => ChangeStatus(JobStatus.Done);
    public void Fail() => ChangeStatus(JobStatus.Failed);
    public void Cancel() => ChangeStatus(JobStatus.Cancelled);

    private void ChangeStatus(JobStatus next)
    {
        EnumGuard.ThrowIfUndefined(next);

        // Alle erlaubten Übergänge. Was hier nicht steht, ist verboten.
        var allowed = (Status, next) switch
        {
            (JobStatus.Pending, JobStatus.Running) => true,
            (JobStatus.Pending, JobStatus.Cancelled) => true,
            (JobStatus.Running, JobStatus.Done) => true,
            (JobStatus.Running, JobStatus.Failed) => true,
            _ => false,
        };
        if (!allowed)
            throw new ConflictException(T($"Ein Job im Status {Status} kann nicht auf {next} wechseln."));

        Status = next;
    }

    // Nach dem Start passen die reservierten Mengen sonst nicht mehr zum Job. Beendete Jobs sind Vergangenheit.
    private void EnsurePending()
    {
        if (Status != JobStatus.Pending)
            throw new ConflictException(T($"Nur geplante Jobs lassen sich ändern, '{Name}' ist {Status}."));
    }

    // Ein laufender Job hat noch Ware reserviert.
    public void EnsureCanBeDeleted()
    {
        if (Status == JobStatus.Running)
            throw new ConflictException(T($"'{Name}' läuft noch. Erst abschließen oder abbrechen."));
    }

    public void Rename(string name)
    {
        EnsurePending();
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        name = name.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, MaxNameLength, nameof(name));
        Name = name;
    }

    public void ChangeDescription(string? description)
    {
        EnsurePending();
        description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (description is not null)
            ArgumentOutOfRangeException.ThrowIfGreaterThan(description.Length, MaxDescriptionLength, nameof(description));
        Description = description;
    }

    public void Reschedule(DateTime dueDate)
    {
        EnsurePending();
        if (dueDate.Kind != DateTimeKind.Utc)
            throw new ArgumentException(T("DueDate muss in UTC angegeben werden."), nameof(dueDate));
        DueDate = dueDate;
    }

    // Dasselbe Rezept zweimal im Job ergibt keinen Sinn: dann einfach die Portionen erhöhen.
    public JobItem AddRecipe(Guid recipeId, int servings)
    {
        EnsurePending();
        // Vorne prüfen: Sonst würde AddRecipe(x, -3) bei vorhandenem Rezept still Portionen abziehen.
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(servings);

        var existing = _items.FirstOrDefault(i => i.RecipeId == recipeId);
        if (existing is not null)
        {
            existing.ChangeServings(existing.Servings + servings);
            return existing;
        }

        var item = new JobItem(recipeId, servings);
        _items.Add(item);
        return item;
    }

    // Ein Job nur zum Planen, ohne Datenbank: für die Demo der Küche und für Tests.
    public static Job ForPlanning(string name, IEnumerable<(Recipe Recipe, int Servings)> items)
    {
        var job = new Job(name, DateTime.UtcNow);
        job._items.AddRange(items.Select(i => new JobItem(i.Recipe, i.Servings)));
        return job;
    }

    public bool RemoveRecipe(Guid recipeId)
    {
        EnsurePending();
        return _items.RemoveAll(i => i.RecipeId == recipeId) > 0;
    }

    // Gleicht die Items mit der gewünschten Liste ab, statt alles zu löschen und neu anzulegen.
    // Grund: Der Unique-Index (JobId, RecipeId) würde sonst beim Speichern kollidieren,
    // weil EF die INSERTs vor den DELETEs ausführen kann.
    public void ReplaceItems(IEnumerable<(Guid RecipeId, int Servings)> items)
    {
        EnsurePending();
        // Erst alles prüfen, dann ändern: Sonst gleicht (x, 3) + (x, -1) sich zu 2 aus,
        // und ein Fehler mittendrin würde den Job halb geändert zurücklassen.
        var list = items.ToList();
        foreach (var (_, servings) in list)
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(servings, nameof(items));

        var desired = list
            .GroupBy(i => i.RecipeId)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.Servings));

        _items.RemoveAll(i => !desired.ContainsKey(i.RecipeId));

        foreach (var (recipeId, servings) in desired)
        {
            var existing = _items.FirstOrDefault(i => i.RecipeId == recipeId);
            if (existing is null)
                _items.Add(new JobItem(recipeId, servings));
            else
                existing.ChangeServings(servings);
        }
    }
}
