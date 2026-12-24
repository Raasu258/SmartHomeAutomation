using SmartHomeAutomation.Api.HomeAssistant;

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
        return services;
    }
}
