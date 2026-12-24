using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application.Mappings;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Tests.Application;

// Diät und Allergene eines Rezepts werden nicht gespeichert, sondern beim Mapping aus den Zutaten berechnet.
// Ändert sich ein Produkt im Katalog, ist das Rezept damit automatisch aktuell.
public class RecipeMappingsTests
{
    private static ProductDto Food(string name, DietType diet, params Allergen[] allergens) => new(
        Guid.NewGuid(), name, MeasuringUnit.Gram, ProductOrigin.UserCreated, IsArchived: false, DeletionRequestedAt: null, CreatedAt: DateTime.UtcNow,
        new FoodDetailsDto(FoodCategory.Other, diet, allergens, Dosing: null), DefaultStorageLocationId: null, ImageId: null, CategoryId: null,
        CustomFieldValues: [], MinimumStock: null, IsAlwaysAvailable: false);

    private static (Recipe Recipe, Dictionary<Guid, ProductDto> Products) RecipeWith(params ProductDto[] products)
    {
        var recipe = new Recipe("Test", "muster", 2);
        foreach (var product in products)
            recipe.AddIngredient(product.Id, 100, MeasuringUnit.Gram);

        return (recipe, products.ToDictionary(p => p.Id));
    }

    [Fact]
    public void Diet_IsTheWeakestIngredient()
    {
        var (recipe, products) = RecipeWith(
            Food("Nudeln", DietType.Vegan),
            Food("Parmesan", DietType.Vegetarian),
            Food("Lachs", DietType.Pescetarian));

        Assert.Equal(DietType.Pescetarian, recipe.ToDto(products).Diet);
    }

    [Fact]
    public void Diet_OneMeatIngredient_MakesRecipeOmnivore()
    {
        var (recipe, products) = RecipeWith(Food("Nudeln", DietType.Vegan), Food("Speck", DietType.Omnivore));

        Assert.Equal(DietType.Omnivore, recipe.ToDto(products).Diet);
    }

    [Fact]
    public void Diet_AllVegan_StaysVegan()
    {
        var (recipe, products) = RecipeWith(Food("Nudeln", DietType.Vegan), Food("Tomate", DietType.Vegan));

        Assert.Equal(DietType.Vegan, recipe.ToDto(products).Diet);
    }

    [Fact]
    public void Diet_NoIngredients_IsUnknown()
    {
        var (recipe, products) = RecipeWith();

        Assert.Null(recipe.ToDto(products).Diet);
    }

    [Fact]
    public void Allergens_AreUnionOfAllIngredients_DistinctAndSorted()
    {
        var (recipe, products) = RecipeWith(
            Food("Nudeln", DietType.Vegan, Allergen.Gluten),
            Food("Pesto", DietType.Vegetarian, Allergen.Nuts, Allergen.Milk),
            Food("Parmesan", DietType.Vegetarian, Allergen.Milk));

        Assert.Equal([Allergen.Gluten, Allergen.Milk, Allergen.Nuts], recipe.ToDto(products).Allergens);
    }

    [Fact]
    public void Allergens_NoneInIngredients_EmptyList()
    {
        var (recipe, products) = RecipeWith(Food("Tomate", DietType.Vegan));

        Assert.Empty(recipe.ToDto(products).Allergens);
    }

    [Fact]
    public void ArchivedProduct_StillCountsForAllergens()
    {
        // Archiviert heißt "nicht mehr neu verwenden", nicht "existiert nicht". Die Milch ist trotzdem im Essen.
        var cheese = Food("Parmesan", DietType.Vegetarian, Allergen.Milk) with { IsArchived = true };
        var (recipe, products) = RecipeWith(cheese);

        Assert.Equal([Allergen.Milk], recipe.ToDto(products).Allergens);
    }

    [Fact]
    public void UnknownProduct_ShowsPlaceholderName()
    {
        var recipe = new Recipe("Test", "muster", 2);
        recipe.AddIngredient(Guid.NewGuid(), 100, MeasuringUnit.Gram);

        var dto = recipe.ToDto(new Dictionary<Guid, ProductDto>());

        Assert.Equal("(unbekanntes Produkt)", dto.Ingredients.Single().ProductName);
    }

    [Fact]
    public void UnknownProduct_MakesDietUnknown_AndSetsFlag()
    {
        // Vorher wurde das fehlende Produkt übersprungen: Das Rezept hieß "vegan", obwohl niemand wusste, was drin ist.
        var pasta = Food("Nudeln", DietType.Vegan, Allergen.Gluten);
        var (recipe, products) = RecipeWith(pasta);
        recipe.AddIngredient(Guid.NewGuid(), 50, MeasuringUnit.Gram);   // nicht im Katalog

        var dto = recipe.ToDto(products);

        Assert.Null(dto.Diet);
        Assert.True(dto.HasUnknownProducts);
        Assert.Equal([Allergen.Gluten], dto.Allergens);   // die bekannten Allergene bleiben sichtbar
    }

    [Fact]
    public void AllProductsKnown_FlagIsFalse()
    {
        var (recipe, products) = RecipeWith(Food("Nudeln", DietType.Vegan));

        Assert.False(recipe.ToDto(products).HasUnknownProducts);
    }

    [Fact]
    public void StepIngredient_UsesUnitAndNameOfIngredient()
    {
        var pasta = Food("Nudeln", DietType.Vegan);
        var recipe = new Recipe("Test", "muster", 2);
        var ingredient = recipe.AddIngredient(pasta.Id, 200, MeasuringUnit.Gram);
        recipe.AddStep("Kochen", null, TimeSpan.FromMinutes(10), [(ingredient.Id, 150m)]);

        var used = recipe.ToDto(new Dictionary<Guid, ProductDto> { [pasta.Id] = pasta }).Steps.Single().UsedIngredients.Single();

        Assert.Equal("Nudeln", used.ProductName);
        Assert.Equal(150m, used.Amount);
        Assert.Equal(MeasuringUnit.Gram, used.Unit);
    }
}
