using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Ein ESP32. Arbeitet nicht selbst, aber stürzt er ab, verstummen alle Geräte an ihm (SimulatedKitchen.IsPowered).
// Dass er selbst danach noch eine Störung meldet, übernimmt in echt der Broker: Das ist der "Last Will" von MQTT.
internal sealed class VirtualController(LayoutStation layout, SimulatedKitchen kitchen) : VirtualStation(layout, kitchen)
{
    protected override bool NeedsPot => false;
    protected override bool CanDo(StationCommand command) => false;
    protected override void Work(StationCommand command, TimeSpan time) { }
}
