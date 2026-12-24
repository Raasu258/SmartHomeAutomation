using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Inventory.Domain.Entities;

// Ein Lebensmittel ist ein Product mit Ernährungsinfos. Nur FoodProducts dürfen Zutaten in Rezepten sein.
internal sealed class FoodProduct : Product
{
    private List<Allergen> _allergens = [];

    public FoodCategory Category { get; private set; }     // Gemüse, Obst, Milchprodukt, …
    public DietType Diet { get; private set; }             // Tomate: Vegan, Ei: Vegetarian, Lachs: Pescetarian
    public IReadOnlyList<Allergen> Allergens => _allergens;
    public DosingKind? Dosing { get; private set; }        // null = noch nicht angegeben

    private FoodProduct() { }  // für EF Core

    public FoodProduct(
        string name,
        MeasuringUnit defaultUnit,
        ProductOrigin origin,
        FoodCategory category,
        DietType diet,
        IEnumerable<Allergen>? allergens = null,
        DosingKind? dosing = null)
        : base(name, defaultUnit, origin)
    {
        ChangeFoodDetails(category, diet, allergens ?? [], dosing);
    }

    public void ChangeFoodDetails(FoodCategory category, DietType diet, IEnumerable<Allergen> allergens, DosingKind? dosing)
    {
        EnumGuard.ThrowIfUndefined(category);
        EnumGuard.ThrowIfUndefined(diet);
        var allergenList = allergens.Distinct().Order().ToList();
        foreach (var allergen in allergenList)
            EnumGuard.ThrowIfUndefined(allergen, nameof(allergens));
        if (dosing is { } kind)
            EnumGuard.ThrowIfUndefined(kind, nameof(dosing));

        Category = category;
        Diet = diet;
        _allergens = allergenList;
        Dosing = dosing;
    }
}
