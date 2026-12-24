using SmartHomeAutomation.Api.HomeAssistant;
using SmartHomeAutomation.Api.Stations;
using SmartHomeAutomation.Kitchen.Application.Contracts;

namespace SmartHomeAutomation.Api.Mqtt;

internal static class MqttRegistration
{
    public static IServiceCollection AddMqtt(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection("Mqtt").Get<MqttSettings>() ?? new MqttSettings();
        if (!settings.IsEnabled)
            return services;

        services.AddSingleton(settings);
        // Dieselbe Instanz als Hintergrunddienst (hält die Verbindung) und zum Benutzen in anderen Klassen.
        services.AddSingleton<MqttConnection>();
        services.AddHostedService(sp => sp.GetRequiredService<MqttConnection>());

        services.AddScoped<HomeAssistantSensors>();
        services.AddHostedService<HomeAssistantPublisher>();

        // Ersetzt das NoStationGateway aus dem Kitchen-Modul: Die letzte Anmeldung gewinnt. Deshalb nach AddKitchenModule.
        services.AddSingleton<MqttStationGateway>();
        services.AddSingleton<IStationGateway>(sp => sp.GetRequiredService<MqttStationGateway>());
        services.AddHostedService(sp => sp.GetRequiredService<MqttStationGateway>());
        return services;
    }
}
