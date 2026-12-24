using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Kitchen.Application.Contracts;
using SmartHomeAutomation.Kitchen.Application.Services;
using SmartHomeAutomation.Kitchen.Data;

namespace SmartHomeAutomation.Kitchen;

public static class KitchenModule
{
    public static IServiceCollection AddKitchenModule(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<KitchenDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", KitchenDbContext.Schema)));

        services.AddScoped<IRecipeService, RecipeService>();
        services.AddScoped<IJobService, JobService>();
        services.AddScoped<IAvailabilityService, AvailabilityService>();
        services.AddScoped<IShoppingListService, ShoppingListService>();
        services.AddScoped<IRecipeSuggestionService, RecipeSuggestionService>();
        services.AddScoped<IRecipeImageService, RecipeImageService>();
        services.AddScoped<IRecipeSeeder, RecipeSeeder>();

        // Kitchen beantwortet Inventorys Frage "Wird das Produkt noch verwendet?" (für das Löschen von Produkten).
        services.AddScoped<IProductUsageCheck, RecipeProductUsageCheck>();

        return services;
    }

    // Der DbContext ist internal, deshalb bietet das Modul das Migrieren selbst an.
    public static async Task MigrateKitchenDatabaseAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KitchenDbContext>();
        await db.Database.MigrateAsync(ct);
    }
}
