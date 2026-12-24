using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Stock;
using SmartHomeAutomation.Kitchen.Contracts.Recipes;

namespace SmartHomeAutomation.Kitchen.Domain.Entities;

// Aggregate Root: Zutaten, Schritte und Maschinenrezept werden ausschließlich über Methoden dieser Klasse geändert.
internal sealed class Recipe
{
    public const int MaxNameLength = 200;
    public const int MaxDescriptionLength = 500;
    public const int MaxCreatorLength = 100;

    private readonly List<Ingredient> _ingredients = [];
    private readonly List<CookingStep> _cookingSteps = [];

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Description { get; private set; }
    public int Servings { get; private set; }   // Für wie viele Portionen gelten die Mengen?
    public string Creator { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }

    // Verweis auf ein StoredImage in kitchen."Images". Die Bytes lädt nur, wer das Bild wirklich abruft.
    public Guid? ImageId { get; private set; }

    // Zählt hoch, wenn sich etwas ändert, das fürs Kochen zählt (siehe RecipeService.UpdateAsync).
    // Daran merkt das Maschinenrezept, dass es veraltet ist.
    public int Revision { get; private set; } = 1;

    // Die Fassung für die automatische Küche. Null = noch keine, dann ist alles Handarbeit.
    public MachineRecipe? MachineRecipe { get; private set; }

    public IReadOnlyList<Ingredient> Ingredients => _ingredients;
    public IReadOnlyList<CookingStep> CookingSteps => _cookingSteps;

    public TimeSpan CookingTime =>
        _cookingSteps.Aggregate(TimeSpan.Zero, (total, step) => total + step.Duration);

    private Recipe() { }  // für EF Core

    public Recipe(string name, string creator, int servings, string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(creator);
        creator = creator.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(creator.Length, MaxCreatorLength, nameof(creator));

        Id = Guid.CreateVersion7();
        CreatedAt = DateTime.UtcNow;
        Creator = creator;
        Rename(name);
        ChangeServings(servings);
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

    public void ChangeServings(int servings)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(servings);
        Servings = servings;
    }

    // Das Bild selbst legt der RecipeImageService an. Die Entity merkt sich nur, welches es ist.
    public void ChangeImage(Guid? imageId)
    {
        if (imageId == Guid.Empty)
            throw new ArgumentException(T("Bild-Id darf nicht leer sein. Kein Bild = null."), nameof(imageId));
        ImageId = imageId;
    }

    // productId verweist auf ein FoodProduct im Inventory-Katalog. Ob es existiert, prüft der RecipeService,
    // denn die Entity kennt den Katalog nicht.
    public Ingredient AddIngredient(Guid productId, decimal amount, MeasuringUnit unit, string? note = null)
    {
        var ingredient = new Ingredient(productId, amount, unit, note);
        _ingredients.Add(ingredient);
        return ingredient;
    }

    // Zutaten umgerechnet auf andere Portionen: Rezept für 4, gekocht für 6 → 1,5-fache Menge.
    // Erst multiplizieren, dann teilen, sonst entstehen unnötige Rundungsfehler (1/3 * 3 ≠ 1).
    public IEnumerable<ProductAmount> IngredientsFor(int servings)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(servings);
        return _ingredients.Select(i => new ProductAmount(i.ProductId, i.Amount * servings / Servings, i.Unit));
    }

    public bool RemoveIngredient(Guid ingredientId)
    {
        foreach (var step in _cookingSteps)
            step.RemoveIngredient(ingredientId);

        return _ingredients.RemoveAll(i => i.Id == ingredientId) > 0;
    }

    public void ClearIngredients()
    {
        foreach (var step in _cookingSteps)
            foreach (var used in step.UsedIngredients.ToList())
                step.RemoveIngredient(used.IngredientId);

        _ingredients.Clear();
    }

    // Die Reihenfolge ergibt sich aus der Einfügereihenfolge (1, 2, 3, …).
    public CookingStep AddStep(
        string name,
        string? description,
        TimeSpan duration,
        IEnumerable<(Guid IngredientId, decimal Amount)>? usedIngredients = null)
    {
        var step = new CookingStep(_cookingSteps.Count + 1, name, description, duration);

        foreach (var (ingredientId, amount) in usedIngredients ?? [])
        {
            EnsureEnoughLeft(ingredientId, amount);
            step.UseIngredient(ingredientId, amount);
        }

        _cookingSteps.Add(step);
        return step;
    }

    public void ClearSteps() => _cookingSteps.Clear();

    public void StartNewRevision() => Revision++;

    // Legt das Maschinenrezept an oder ersetzt seine Schritte. Danach gilt es als geprüft für die aktuelle Revision.
    public void ChangeMachineRecipe(IReadOnlyList<MachineStepInput> steps)
    {
        if (MachineRecipe is null)
            MachineRecipe = new MachineRecipe(this, steps);
        else
            MachineRecipe.ReplaceSteps(this, steps);
    }

    public void RemoveMachineRecipe() => MachineRecipe = null;

    // Über alle Schritte hinweg darf nicht mehr verbraucht werden, als die Zutat hergibt.
    private void EnsureEnoughLeft(Guid ingredientId, decimal amount)
    {
        var ingredient = _ingredients.FirstOrDefault(i => i.Id == ingredientId)
                         ?? throw new ArgumentException(T($"Zutat {ingredientId} gehört nicht zu diesem Rezept."));

        var alreadyUsed = _cookingSteps
            .SelectMany(s => s.UsedIngredients)
            .Where(u => u.IngredientId == ingredientId)
            .Sum(u => u.Amount);

        if (alreadyUsed + amount > ingredient.Amount)
            throw new ArgumentException(
                T($"Zutat {ingredientId}: {alreadyUsed + amount} {ingredient.Unit} verplant, vorhanden sind nur {ingredient.Amount}."));
    }
}
