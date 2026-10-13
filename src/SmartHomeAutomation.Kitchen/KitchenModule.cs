using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
        services.AddScoped<IRecipeImageService, RecipeImageService>();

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
