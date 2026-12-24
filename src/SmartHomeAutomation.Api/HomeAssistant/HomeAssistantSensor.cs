namespace SmartHomeAutomation.Api.HomeAssistant;

// Ein Wert, den Home Assistant als Sensor anzeigt. State ist der Hauptwert (höchstens 255 Zeichen, meist eine Zahl),
// Attributes die Einzelheiten dazu.
// Name bestimmt den Namen in Home Assistant: "Einkaufsliste" → sensor.smarthome_einkaufsliste. Deshalb ohne Umlaute.
internal sealed record HomeAssistantSensor(
    string Id, string Name, string Icon, object? State, object Attributes, string? Unit = null, string? DeviceClass = null)
{
    public string StateTopic => $"smarthome/{Id}";

    // Unter diesem Thema sucht Home Assistant nach neuen Geräten ("MQTT Discovery").
    public string DiscoveryTopic => $"homeassistant/sensor/smarthome/{Id}/config";

    // Die Feldnamen gibt Home Assistant vor: https://www.home-assistant.io/integrations/sensor.mqtt/
    public object DiscoveryPayload => new Dictionary<string, object?>
    {
        ["name"] = Name,
        ["unique_id"] = $"smarthome_{Id}",
        ["icon"] = Icon,
        ["state_topic"] = StateTopic,
        ["value_template"] = "{{ value_json.state }}",
        ["json_attributes_topic"] = StateTopic,
        ["json_attributes_template"] = "{{ value_json.attributes | tojson }}",
        ["availability_topic"] = Mqtt.MqttConnection.StatusTopic,
        ["device"] = new { identifiers = new[] { "smarthome" }, name = "SmartHome" },
        // Weglassen statt null schicken, Home Assistant lehnt den Sensor sonst ab.
        ["unit_of_measurement"] = Unit,
        ["device_class"] = DeviceClass,
    }.Where(entry => entry.Value is not null).ToDictionary();

    public object StatePayload => new { state = State, attributes = Attributes };
}
