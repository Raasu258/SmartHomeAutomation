using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using SmartHomeAutomation.Localization;
using SmartHomeAutomation.UI.Api;
using SmartHomeAutomation.UI.Settings;

namespace SmartHomeAutomation.UI;

public static class UiServiceCollectionExtensions
{
    // Einziger Einstiegspunkt für die Hosts (Web und Mobile). Sie liefern nur die plattformspezifischen Teile.
    public static IServiceCollection AddSmartHomeUi(this IServiceCollection services, IServerSettings serverSettings)
    {
        services.AddSingleton(serverSettings);
        // Meldungen unten: Oben rechts sitzen die Knöpfe der Seiten, und eine Fehlermeldung würde "Speichern" verdecken.
        services.AddMudServices(mud => mud.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomCenter);

        // Der Delegate läuft bei jedem CreateClient: Eine geänderte Server-Adresse gilt sofort, ohne App-Neustart.
        services.AddHttpClient(ApiClientBase.HttpClientName, (sp, http) =>
            {
                http.BaseAddress = sp.GetRequiredService<IServerSettings>().BaseAddress;
                http.DefaultRequestHeaders.AcceptLanguage.ParseAdd(Languages.Current);   // Fehlermeldungen in unserer Sprache
            })
            .AddHttpMessageHandler<UnauthorizedHandler>();
        services.AddTransient<UnauthorizedHandler>();
        services.AddSingleton<AuthState>();
        services.AddScoped<AuthApi>();

        services.AddScoped<ProductsApi>();
        services.AddScoped<RecipesApi>();
        services.AddScoped<JobsApi>();
        services.AddScoped<ShoppingListApi>();
        services.AddScoped<ServerApi>();
        services.AddScoped<StorageLocationsApi>();
        services.AddScoped<ProductCategoriesApi>();
        services.AddScoped<StockApi>();
        services.AddScoped<StoresApi>();
        services.AddScoped<VariantsApi>();
        services.AddScoped<BarcodesApi>();
        services.AddScoped<ReceiptsApi>();
        services.AddScoped<InventorySettingsApi>();
        services.AddSingleton<ImageUrls>();

        // Scoped = pro Browser-Tab bzw. App-Instanz (WASM/MAUI kennen nur einen Scope). Hält den Feature-Status.
        services.AddScoped<AppFeatures>();
        services.AddScoped<LanguageSettings>();

        return services;
    }
}
