using SmartHomeAutomation.Kitchen.Application;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Tests.Domain;

public class WiringTests
{
    private static readonly Placement Somewhere = new(0, 0, 0, 0, 1, 1, 1);

    private readonly Station _controller = Create(StationKind.Controller);

    // Vergisst man bei einem neuen Gerät die Zeile in Wiring.SignalsOf, fällt es hier auf.
    [Fact]
    public void EveryDevice_FitsOnAnEmptyController()
    {
        foreach (var kind in Enum.GetValues<StationKind>().Where(k => k.IsDevice() && k != StationKind.Controller))
        {
            var station = Create(kind);
            station.Connect(_controller, []);

            Assert.Equal(_controller.Id, station.ControllerId);
            Assert.Equal(Wiring.SignalsOf(kind).Order(), station.Wires.Select(w => w.Signal).Order());
            Assert.All(station.Wires, w => Assert.Contains(w.Pin, Esp32.PinsFor(Wiring.ModeOf(w.Signal))));
            Assert.Equal(station.Wires.Count, station.Wires.Select(w => w.Pin).Distinct().Count());
        }
    }

    [Fact]
    public void Pins_FollowTheRulesOfTheChip()
    {
        int[] forbidden = [0, 1, 2, 3, 5, 6, 7, 8, 9, 10, 11, 12, 15];
        Assert.All(Enum.GetValues<PinMode>(), mode => Assert.Empty(Esp32.PinsFor(mode).Intersect(forbidden)));
        Assert.Empty(Esp32.PinsFor(PinMode.Output).Intersect([34, 35, 36, 39]));
        Assert.All(Esp32.PinsFor(PinMode.Analog), pin => Assert.InRange(pin, 32, 39));   // ADC2 geht nicht mit WLAN
    }

    [Fact]
    public void FullController_RefusesTheNextDevice_AndChangesNothing()
    {
        var used = new List<int>();
        for (var i = 0; i < 2; i++)
        {
            var belt = Create(StationKind.Transporter);
            belt.Connect(_controller, used);
            used.AddRange(belt.Wires.Select(w => w.Pin));
        }
        var other = Create(StationKind.Controller);
        var third = Create(StationKind.Transporter);
        third.Connect(other, []);

        Assert.Throws<ConflictException>(() => third.Connect(_controller, used.Concat(Esp32.PinsFor(PinMode.Output).Take(12))));

        Assert.Equal(other.Id, third.ControllerId);
    }

    [Fact]
    public void Pin_CanBeChanged_ToAFreeOneThatFits()
    {
        var hob = Create(StationKind.Hob);
        hob.Connect(_controller, []);

        hob.ChangePin(Signal.Heater, 27, [13]);

        Assert.Equal(27, hob.Wires.Single(w => w.Signal == Signal.Heater).Pin);
        Assert.Throws<ConflictException>(() => hob.ChangePin(Signal.Heater, 13, [13]));
        Assert.Throws<ArgumentException>(() => hob.ChangePin(Signal.Heater, 34, []));              // kann nur Eingang
        Assert.Throws<ArgumentException>(() => hob.ChangePin(Signal.TemperatureSensor, 25, []));   // ADC2
        Assert.Throws<ArgumentException>(() => hob.ChangePin(Signal.Valve, 25, []));               // hat der Herd nicht
    }

    [Fact]
    public void Device_IsAsRealAsItsController()
    {
        var hob = Create(StationKind.Hob);
        hob.Connect(new Station("Echt", StationKind.Controller, Somewhere, isSimulated: false), []);

        Assert.False(hob.IsSimulated);
        Assert.Throws<ConflictException>(() => hob.Change("Herd", Somewhere, isSimulated: true, null, null));

        hob.Disconnect();
        hob.Change("Herd", Somewhere, isSimulated: true, null, null);
        Assert.True(hob.IsSimulated);
    }

    [Fact]
    public void FurnitureAndControllers_CannotBeConnected()
    {
        Assert.Throws<ConflictException>(() => Create(StationKind.Counter).Connect(_controller, []));
        Assert.Throws<ConflictException>(() => Create(StationKind.Controller).Connect(_controller, []));
        Assert.Throws<ArgumentException>(() => Create(StationKind.Hob).Connect(Create(StationKind.Mixer), []));
    }

    [Fact]
    public void DefaultKitchen_ConnectsEveryDevice_WithoutUsingAPinTwice()
    {
        string[] keys = ["water", "salt", "pepper", "paprika", "olive_oil", "vinegar", "pasta", "rice", "oats", "couscous", "red_lentils", "semolina", "sugar",
            "tomato_sauce", "milk", "cream", "cheese", "frozen_peas"];

        var stations = DefaultKitchen.Build(keys.ToDictionary(k => k, _ => Guid.NewGuid()));

        Assert.All(stations.Where(s => s.Kind.IsDevice() && s.Kind != StationKind.Controller), s => Assert.NotNull(s.ControllerId));
        var pins = stations.SelectMany(s => s.Wires).Select(w => (w.ControllerId, w.Pin)).ToList();
        Assert.Equal(pins.Count, pins.Distinct().Count());
    }

    private static Station Create(StationKind kind) => new(kind.ToString(), kind, Somewhere,
        productId: kind.Doses() ? Guid.NewGuid() : null, capacity: kind == StationKind.Doser ? 100 : null);
}
