using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Inventory.Contracts.Products;

namespace SmartHomeAutomation.Kitchen.Tests.Application;

internal static class TestProducts
{
    public static ProductDto Food(string name, MeasuringUnit unit, DosingKind? dosing) => new(
        Guid.NewGuid(), name, unit, ProductOrigin.UserCreated, false, null, DateTime.UtcNow,
        new FoodDetailsDto(FoodCategory.Other, DietType.Vegan, [], dosing), null, null, null, [], null, false);
}
