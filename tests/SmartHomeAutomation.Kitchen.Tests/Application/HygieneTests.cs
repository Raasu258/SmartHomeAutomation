using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;
using SmartHomeAutomation.Kitchen.Application.Cooking;
using SmartHomeAutomation.Kitchen.Contracts.Vessels;
using SmartHomeAutomation.Kitchen.Domain.Entities;

namespace SmartHomeAutomation.Kitchen.Tests.Application;

public class HygieneTests
{
    private static readonly DateTime Now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Pasta = Guid.NewGuid();
    private static readonly Guid Cheese = Guid.NewGuid();

    [Theory]
    [InlineData(FoodCategory.Other, DietType.Vegan, DosingKind.Granular, SoilLevel.Plant)]
    [InlineData(FoodCategory.Other, DietType.Vegan, DosingKind.Liquid, SoilLevel.Residue)]        // Öl klebt
    [InlineData(FoodCategory.Other, DietType.Vegetarian, DosingKind.Granular, SoilLevel.Residue)]  // Milchpulver
    [InlineData(FoodCategory.Other, DietType.Omnivore, DosingKind.Granular, SoilLevel.Raw)]        // enthält Fleisch, auch wenn die Kategorie es nicht sagt
    [InlineData(FoodCategory.Meat, DietType.Omnivore, DosingKind.Granular, SoilLevel.Raw)]
    [InlineData(FoodCategory.Fish, DietType.Omnivore, DosingKind.NotDosable, SoilLevel.Raw)]
    public void EveryProduct_LeavesItsTrace(FoodCategory category, DietType diet, DosingKind dosing, SoilLevel expected) =>
        Assert.Equal(expected, Hygiene.SoilOf(Product(category, diet, dosing)));

    [Fact]
    public void Water_IsHarmless_AndTheUnknownIsNot()
    {
        Assert.Equal(SoilLevel.Water, Hygiene.SoilOf(Product(FoodCategory.Other, DietType.Vegan, DosingKind.Liquid) with { IsAlwaysAvailable = true }));
        Assert.Equal(SoilLevel.Residue, Hygiene.SoilOf(null));
    }

    // Nudeln in einer Packung mit Ei-Allergen sind trocken. Ein flüssiges Ei ist roh.
    [Theory]
    [InlineData(DosingKind.Granular, SoilLevel.Residue)]
    [InlineData(DosingKind.Liquid, SoilLevel.Raw)]
    public void Egg_IsRaw_UnlessItIsDry(DosingKind dosing, SoilLevel expected)
    {
        var egg = Product(FoodCategory.Other, DietType.Vegetarian, dosing);
        Assert.Equal(expected, Hygiene.SoilOf(egg with { Food = egg.Food! with { Allergens = [Allergen.Eggs] } }));
    }

    [Theory]
    [InlineData(SoilLevel.Water, 60, true)]
    [InlineData(SoilLevel.Water, 121, false)]    // auch Wasser wird schlecht, wenn es lange steht
    [InlineData(SoilLevel.Plant, 60, true)]
    [InlineData(SoilLevel.Plant, 121, false)]
    [InlineData(SoilLevel.Residue, 1, false)]
    [InlineData(SoilLevel.Raw, 1, false)]
    public void SameIngredientAgain_IsFineForAWhile(SoilLevel soil, int minutes, bool expected) =>
        Assert.Equal(expected, Hygiene.CanReuse(Used(soil, minutes), [Pasta], Now));

    [Fact]
    public void WhatWasInside_MustBeInTheNextDishToo()
    {
        Assert.True(Hygiene.CanReuse(Used(SoilLevel.Plant, 5), [Pasta, Cheese], Now));
        Assert.False(Hygiene.CanReuse(Used(SoilLevel.Plant, 5), [Cheese], Now));
        Assert.True(Hygiene.CanReuse(Used(SoilLevel.Water, 5) with { Contents = [] }, [Cheese], Now));
    }

    private static VesselState Used(SoilLevel soil, int minutes) =>
        new(Guid.NewGuid(), VesselKind.Box, 1, Guid.NewGuid(), 1, soil, [Pasta], Now.AddMinutes(-minutes));

    private static ProductDto Product(FoodCategory category, DietType diet, DosingKind dosing)
    {
        var product = TestProducts.Food("Test", MeasuringUnit.Gram, dosing);
        return product with { Food = product.Food! with { Category = category, Diet = diet } };
    }
}
