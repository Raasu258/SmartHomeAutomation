namespace SmartHomeAutomation.Kitchen.Domain.Entities;

// "In diesem Job wird Rezept X für N Portionen gekocht."
// Gehört zum Aggregate Job, verweist aber auf das eigenständige Aggregate Recipe.
internal sealed class JobItem
{
    public Guid Id { get; private set; }
    public Guid JobId { get; private set; }
    public Guid RecipeId { get; private set; }
    public Recipe Recipe { get; private set; } = null!;
    public int Servings { get; private set; }

    private JobItem() { }  // für EF Core

    internal JobItem(Guid recipeId, int servings)
    {
        if (recipeId == Guid.Empty)
            throw new ArgumentException(T("RecipeId darf nicht leer sein."), nameof(recipeId));

        Id = Guid.CreateVersion7();
        RecipeId = recipeId;
        ChangeServings(servings);
    }

    // Für Jobs, die nie in die Datenbank kommen. Sonst füllt EF die Navigation beim Laden.
    internal JobItem(Recipe recipe, int servings) : this(recipe.Id, servings) => Recipe = recipe;

    internal void ChangeServings(int servings)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(servings);
        Servings = servings;
    }
}
