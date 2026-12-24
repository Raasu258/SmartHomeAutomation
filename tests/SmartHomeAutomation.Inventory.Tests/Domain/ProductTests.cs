using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Domain.Entities;

namespace SmartHomeAutomation.Inventory.Tests.Domain;

public class ProductTests
{
    [Fact]
    public void Constructor_TrimsName()
    {
        var product = new Product("  Alufolie ", MeasuringUnit.Piece, ProductOrigin.UserCreated);

        Assert.Equal("Alufolie", product.Name);
        Assert.False(product.IsArchived);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Rename_Blank_Throws(string name)
    {
        var product = new Product("Alufolie", MeasuringUnit.Piece, ProductOrigin.UserCreated);

        Assert.ThrowsAny<ArgumentException>(() => product.Rename(name));
    }

    [Fact]
    public void Rename_TooLong_Throws()
    {
        var product = new Product("Alufolie", MeasuringUnit.Piece, ProductOrigin.UserCreated);

        Assert.Throws<ArgumentOutOfRangeException>(() => product.Rename(new string('a', Product.MaxNameLength + 1)));
    }

    [Fact]
    public void Rename_ExactlyMaxLength_IsAllowed()
    {
        var product = new Product("Alufolie", MeasuringUnit.Piece, ProductOrigin.UserCreated);

        product.Rename(new string('a', Product.MaxNameLength));

        Assert.Equal(Product.MaxNameLength, product.Name.Length);
    }

    [Fact]
    public void ArchiveAndRestore_ToggleFlag()
    {
        var product = new Product("Alufolie", MeasuringUnit.Piece, ProductOrigin.UserCreated);

        product.Archive();
        Assert.True(product.IsArchived);

        product.Restore();
        Assert.False(product.IsArchived);
    }

    [Fact]
    public void RequestDeletion_ArchivesAndKeepsFirstTimestamp()
    {
        var product = new Product("Alufolie", MeasuringUnit.Piece, ProductOrigin.UserCreated);

        product.RequestDeletion();
        var first = product.DeletionRequestedAt;
        product.RequestDeletion();

        Assert.True(product.IsArchived);
        Assert.NotNull(first);
        Assert.Equal(first, product.DeletionRequestedAt);
    }

    [Fact]
    public void Restore_CancelsDeletionRequest()
    {
        var product = new Product("Alufolie", MeasuringUnit.Piece, ProductOrigin.UserCreated);
        product.RequestDeletion();

        product.Restore();

        Assert.False(product.IsArchived);
        Assert.Null(product.DeletionRequestedAt);
    }

    [Fact]
    public void ChangeDefaultUnit_Undefined_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Product("Alufolie", (MeasuringUnit)99, ProductOrigin.UserCreated));

    [Fact]
    public void DefaultStorageLocation_IsOptional()
    {
        var product = new Product("Alufolie", MeasuringUnit.Piece, ProductOrigin.UserCreated);
        Assert.Null(product.DefaultStorageLocationId);

        var drawer = Guid.NewGuid();
        product.ChangeDefaultStorageLocation(drawer);
        Assert.Equal(drawer, product.DefaultStorageLocationId);

        product.ChangeDefaultStorageLocation(null);
        Assert.Null(product.DefaultStorageLocationId);
    }

    [Fact]
    public void DefaultStorageLocation_EmptyGuid_Throws() =>
        // Guid.Empty ist fast immer ein Fehler im Client (nicht ausgewählt), nicht "kein Lagerort".
        Assert.Throws<ArgumentException>(() => new Product("Alufolie", MeasuringUnit.Piece, ProductOrigin.UserCreated).ChangeDefaultStorageLocation(Guid.Empty));

    [Fact]
    public void Category_IsOptionalAndCanBeRemoved()
    {
        var product = new Product("Alufolie", MeasuringUnit.Piece, ProductOrigin.UserCreated);
        Assert.Null(product.CategoryId);

        var household = Guid.NewGuid();
        product.ChangeCategory(household);
        Assert.Equal(household, product.CategoryId);

        product.ChangeCategory(null);
        Assert.Null(product.CategoryId);
    }

    [Fact]
    public void Category_EmptyGuid_Throws() =>
        Assert.Throws<ArgumentException>(() => new Product("Alufolie", MeasuringUnit.Piece, ProductOrigin.UserCreated).ChangeCategory(Guid.Empty));

    [Fact]
    public void Image_IsOptionalAndCanBeRemoved()
    {
        var product = new Product("Alufolie", MeasuringUnit.Piece, ProductOrigin.UserCreated);
        Assert.Null(product.ImageId);

        var image = Guid.NewGuid();
        product.ChangeImage(image);
        Assert.Equal(image, product.ImageId);

        product.ChangeImage(null);
        Assert.Null(product.ImageId);
    }

    [Fact]
    public void Image_EmptyGuid_Throws() =>
        Assert.Throws<ArgumentException>(() => new Product("Alufolie", MeasuringUnit.Piece, ProductOrigin.UserCreated).ChangeImage(Guid.Empty));
}

public class FoodProductTests
{
    [Fact]
    public void Allergens_AreDeduplicatedAndSorted()
    {
        // Sortiert nach Enum-Wert, damit Vergleiche und Anzeige stabil sind, egal in welcher Reihenfolge die UI schickt.
        var food = new FoodProduct("Pesto", MeasuringUnit.Gram, ProductOrigin.UserCreated, FoodCategory.Other, DietType.Vegetarian,
            [Allergen.Nuts, Allergen.Milk, Allergen.Nuts]);

        Assert.Equal([Allergen.Milk, Allergen.Nuts], food.Allergens);
    }

    [Fact]
    public void Allergens_NullMeansNone()
    {
        var food = new FoodProduct("Tomate", MeasuringUnit.Piece, ProductOrigin.UserCreated, FoodCategory.Vegetable, DietType.Vegan, allergens: null);

        Assert.Empty(food.Allergens);
    }

    [Fact]
    public void ChangeFoodDetails_ReplacesAllergens_DoesNotMerge()
    {
        var food = new FoodProduct("Brot", MeasuringUnit.Piece, ProductOrigin.UserCreated, FoodCategory.Grain, DietType.Vegan, [Allergen.Gluten, Allergen.Sesame]);

        food.ChangeFoodDetails(FoodCategory.Grain, DietType.Vegetarian, [Allergen.Milk], dosing: null);

        Assert.Equal([Allergen.Milk], food.Allergens);
        Assert.Equal(DietType.Vegetarian, food.Diet);
    }

    // Diet 99 wäre "veganer als vegan" und würde die Min-Berechnung im Rezept kippen.
    [Fact]
    public void UndefinedDiet_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new FoodProduct("Tofu", MeasuringUnit.Gram, ProductOrigin.UserCreated, FoodCategory.Other, (DietType)99));

    [Fact]
    public void UndefinedCategory_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new FoodProduct("Tofu", MeasuringUnit.Gram, ProductOrigin.UserCreated, (FoodCategory)99, DietType.Vegan));

    [Fact]
    public void UndefinedAllergen_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new FoodProduct("Tofu", MeasuringUnit.Gram, ProductOrigin.UserCreated,FoodCategory.Other, DietType.Vegan, [Allergen.Soy, (Allergen)99]));

    [Fact]
    public void UndefinedDosing_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new FoodProduct("Tofu", MeasuringUnit.Gram, ProductOrigin.UserCreated, FoodCategory.Other, DietType.Vegan, dosing: (DosingKind)99));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(0.0001)]
    public void InvalidMinimumStock_Throws(double minimum)
    {
        var product = new Product("Alufolie", MeasuringUnit.Piece, ProductOrigin.UserCreated);

        Assert.Throws<ArgumentOutOfRangeException>(() => product.ChangeStockRules((decimal)minimum, isAlwaysAvailable: false));
    }

    [Fact]
    public void AlwaysAvailable_WithMinimumStock_Throws()
    {
        var water = new Product("Wasser", MeasuringUnit.Milliliter, ProductOrigin.UserCreated);

        Assert.Throws<ArgumentException>(() => water.ChangeStockRules(1000, isAlwaysAvailable: true));
    }

    [Fact]
    public void FoodProduct_IsAProduct()
    {
        // TPH: Überall, wo Product erwartet wird (Katalog, Varianten), funktioniert auch ein Lebensmittel.
        Product product = new FoodProduct("Milch", MeasuringUnit.Liter, ProductOrigin.UserCreated, FoodCategory.Dairy, DietType.Vegetarian, [Allergen.Milk]);

        Assert.IsType<FoodProduct>(product);
    }
}
