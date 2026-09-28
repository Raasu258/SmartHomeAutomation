using SmartHomeAutomation.Inventory.Domain.Helper;

namespace SmartHomeAutomation.Inventory.Domain.Entities;

// Ein Lebensmittel ist ein Product mit Ernährungsinfos. Nur FoodProducts dürfen Zutaten in Rezepten sein.
internal sealed class FoodProduct : Product
{
    private List<Allergen> _allergens = [];

    public FoodCategory Category { get; private set; }     // Gemüse, Obst, Milchprodukt, …
    public DietType Diet { get; private set; }             // Tomate: Vegan, Ei: Vegetarian, Lachs: Pescetarian
    public IReadOnlyList<Allergen> Allergens => _allergens;

    private FoodProduct() { }  // für EF Core

    public FoodProduct(
        string name,
        MeasuringUnit defaultUnit,
        FoodCategory category,
        DietType diet,
        IEnumerable<Allergen>? allergens = null,
        string? barcode = null)
        : base(name, defaultUnit, barcode)
    {
        ChangeFoodDetails(category, diet, allergens ?? []);
    }

    public void ChangeFoodDetails(FoodCategory category, DietType diet, IEnumerable<Allergen> allergens)
    {
        Category = category;
        Diet = diet;
        _allergens = allergens.Distinct().Order().ToList();
    }
}
