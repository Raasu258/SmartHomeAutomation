using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartHomeAutomation.Inventory.Application.Contracts;
using SmartHomeAutomation.Inventory.Application.Services;
using SmartHomeAutomation.Inventory.Data;

namespace SmartHomeAutomation.Inventory;

public static class InventoryModule
{
    public static IServiceCollection AddInventoryModule(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<InventoryDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", InventoryDbContext.Schema)));

        services.AddScoped<IProductCatalog, ProductCatalog>();
        services.AddScoped<IStorageLocationService, StorageLocationService>();
        services.AddScoped<IProductCategoryService, ProductCategoryService>();
        services.AddScoped<IStockService, StockService>();
        services.AddScoped<IStoreService, StoreService>();
        services.AddScoped<IProductBarcodeService, ProductBarcodeService>();
        services.AddScoped<IInventorySettingsService, InventorySettingsService>();
        services.AddScoped<IProductImageService, ProductImageService>();
        services.AddScoped<IProductSeeder, ProductSeeder>();

        return services;
    }

    // Der DbContext ist internal, deshalb bietet das Modul das Migrieren selbst an.
    public static async Task MigrateInventoryDatabaseAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        await db.Database.MigrateAsync(ct);
    }
}
