using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Domain.Entities;

// Eine Leitung von einem Gerät (StationId) zu einem Pin einer Steuerung (ControllerId). Geändert wird sie nur über das Gerät.
internal sealed class Wire
{
    public Guid StationId { get; private set; }
    public Signal Signal { get; private set; }
    public Guid ControllerId { get; private set; }
    public int Pin { get; private set; }

    private Wire() { }  // für EF Core

    internal Wire(Guid stationId, Signal signal)
    {
        EnumGuard.ThrowIfUndefined(signal);
        (StationId, Signal) = (stationId, signal);
    }

    internal void PlugInto(Guid controllerId, int pin) => (ControllerId, Pin) = (controllerId, pin);
}
