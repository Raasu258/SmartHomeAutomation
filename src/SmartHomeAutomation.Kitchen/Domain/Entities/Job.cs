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
    public IReadOnlyList<JobItem> Items => _items;

    // Summe der Rezept-Kochzeiten. Portionen skalieren die Zeit bewusst nicht:
    // Doppelt so viel Nudeln kochen dauert nicht doppelt so lange.
    // Voraussetzung: Items inkl. Recipe und dessen CookingSteps wurden geladen.
    public TimeSpan EstimatedDuration =>
        _items.Aggregate(TimeSpan.Zero, (total, item) => total + item.Recipe.CookingTime);

    private Job() { }  // für EF Core

    public Job(string name, DateTime dueDate, string? description = null)
    {
        Id = Guid.CreateVersion7();
        CreatedAt = DateTime.UtcNow;
        Rename(name);
        Reschedule(dueDate);
        ChangeDescription(description);
    }

    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        name = name.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, MaxNameLength, nameof(name));
        Name = name;
    }

    public void ChangeDescription(string? description)
    {
        description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (description is not null)
            ArgumentOutOfRangeException.ThrowIfGreaterThan(description.Length, MaxDescriptionLength, nameof(description));
        Description = description;
    }

    public void Reschedule(DateTime dueDate)
    {
        if (dueDate.Kind != DateTimeKind.Utc)
            throw new ArgumentException("DueDate muss in UTC angegeben werden.", nameof(dueDate));
        DueDate = dueDate;
    }

    // Dasselbe Rezept zweimal im Job ergibt keinen Sinn: dann einfach die Portionen erhöhen.
    public JobItem AddRecipe(Guid recipeId, int servings)
    {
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

    public bool RemoveRecipe(Guid recipeId) =>
        _items.RemoveAll(i => i.RecipeId == recipeId) > 0;

    // Gleicht die Items mit der gewünschten Liste ab, statt alles zu löschen und neu anzulegen.
    // Grund: Der Unique-Index (JobId, RecipeId) würde sonst beim Speichern kollidieren,
    // weil EF die INSERTs vor den DELETEs ausführen kann.
    public void ReplaceItems(IEnumerable<(Guid RecipeId, int Servings)> items)
    {
        var desired = items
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
