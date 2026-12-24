using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Simulator.Model;

namespace SmartHomeAutomation.Simulator.Tests;

public class SimulatedKitchenTests
{
    private readonly LayoutStation _water = Device("Wasser", StationKind.Water, x: 0, MeasuringUnit.Milliliter);
    private readonly LayoutStation _pasta = Device("Nudeln", StationKind.Doser, x: 1, MeasuringUnit.Gram, capacity: 300);
    private readonly LayoutStation _hob = Device("Herd", StationKind.Hob, x: 2);
    private readonly LayoutStation _transporter = Device("Schiene", StationKind.Transporter, x: 0);
    private readonly SimulatedKitchen _kitchen = new();

    public SimulatedKitchenTests() => _kitchen.Apply(new KitchenLayout(1, [_water, _pasta, _hob, _transporter]));

    [Fact]
    public void WaterTakesMinutesToBoil_AndDoesNotGetHotterThan100Degrees()
    {
        Do(_transporter, StationAction.TakePot);
        MovePotTo(_water);
        Do(_water, StationAction.Dose, amount: 1000);
        MovePotTo(_hob);

        var heating = Do(_hob, StationAction.Heat, target: 100, seconds: 600);

        // Ein Liter braucht auf einem 2-kW-Herd vier bis sechs Minuten, danach kocht er zehn.
        Assert.InRange(heating.TotalMinutes, 14, 16);
        Assert.InRange(_kitchen.Pot.Temperature, 99, 100);
    }

    [Fact]
    public void LessPower_TakesLonger()
    {
        Do(_transporter, StationAction.TakePot);
        MovePotTo(_water);
        Do(_water, StationAction.Dose, amount: 500);
        MovePotTo(_hob);
        var full = Run(_hob, StationCommand.New(StationAction.Heat, targetTemperature: 60, seconds: 0)).Duration;
        Do(_transporter, StationAction.TakePot);
        MovePotTo(_water);
        Do(_water, StationAction.Dose, amount: 500);
        MovePotTo(_hob);
        var half = Run(_hob, StationCommand.New(StationAction.Heat, targetTemperature: 60, seconds: 0, power: 50)).Duration;

        Assert.InRange(half / full, 1.9, 2.3);
    }

    [Fact]
    public void ColdPasta_CoolsTheWaterDown_AndThePotCoolsWithoutHeat()
    {
        _kitchen.Pot.Add(1000);
        while (_kitchen.Pot.Temperature < 100)
            _kitchen.Pot.Advance(1600, 1);

        _kitchen.Pot.Add(200);
        var afterPasta = _kitchen.Pot.Temperature;
        Assert.InRange(afterPasta, 80, 95);

        _kitchen.Advance(TimeSpan.FromMinutes(10));
        Assert.InRange(_kitchen.Pot.Temperature, 60, afterPasta - 5);
    }

    // Der Fall, für den es Dosed gibt: Die Steuerung muss wissen, wie viel noch fehlt.
    [Fact]
    public void EmptyHopper_ReportsHowMuchIsAlreadyInThePot_AndWorksAfterRefill()
    {
        Do(_transporter, StationAction.TakePot);
        MovePotTo(_pasta);

        var failed = Run(_pasta, StationCommand.New(StationAction.Dose, amount: 500)).Result;
        Assert.False(failed.Succeeded);
        Assert.Equal(300, failed.Dosed);
        Assert.Equal(0, State(_pasta).Level);

        _kitchen.Receive(_pasta.Id, StationCommand.New(StationAction.Refill));
        Assert.True(Run(_pasta, StationCommand.New(StationAction.Dose, amount: 200)).Result.Succeeded);
        Assert.Equal(100, State(_pasta).Level);
        Assert.Equal(500, _kitchen.Pot.Grams, 3);
    }

    // MQTT darf eine Nachricht doppelt zustellen.
    [Fact]
    public void SameCommandTwice_IsDosedOnce()
    {
        Do(_transporter, StationAction.TakePot);
        MovePotTo(_pasta);
        var command = StationCommand.New(StationAction.Dose, amount: 100);

        Assert.True(Run(_pasta, command).Result.Succeeded);
        _kitchen.Receive(_pasta.Id, command);
        _kitchen.Advance(TimeSpan.FromMinutes(1));

        Assert.Empty(_kitchen.TakeResults());
        Assert.Equal(200, State(_pasta).Level);
    }

    [Fact]
    public void WithoutPotAtTheStation_NothingIsDosed()
    {
        Do(_transporter, StationAction.TakePot);
        MovePotTo(_hob);

        var result = Run(_pasta, StationCommand.New(StationAction.Dose, amount: 100)).Result;

        Assert.False(result.Succeeded);
        Assert.Contains("kein Topf", result.Error);
        Assert.Equal(300, State(_pasta).Level);
    }

    // Ohne simulierten Transport fährt ein Mensch (oder ein echtes Gerät) den Topf. Der Simulator glaubt der Steuerung.
    [Fact]
    public void WithoutTransporter_PotIsAssumedToBeThere()
    {
        _kitchen.Apply(new KitchenLayout(1, [_pasta]));

        Assert.True(Run(_pasta, StationCommand.New(StationAction.Dose, amount: 100)).Result.Succeeded);
    }

    [Fact]
    public void Stop_EndsTheCommand_AndTheHobIsOff()
    {
        _kitchen.Apply(new KitchenLayout(1, [_hob]));
        _kitchen.Pot.Add(1000);
        _kitchen.Receive(_hob.Id, StationCommand.New(StationAction.Heat, targetTemperature: 100, seconds: 600));
        _kitchen.Advance(TimeSpan.FromMinutes(2));

        _kitchen.StopAll();

        Assert.False(Assert.Single(_kitchen.TakeResults()).Result.Succeeded);
        Assert.Null(State(_hob).CommandId);
        var temperature = _kitchen.Pot.Temperature;
        _kitchen.Advance(TimeSpan.FromMinutes(1));
        Assert.True(_kitchen.Pot.Temperature < temperature);
    }

    [Fact]
    public void BrokenStation_RefusesWorkUntilReset()
    {
        _kitchen.Apply(new KitchenLayout(1, [_pasta]));
        _kitchen.Receive(_pasta.Id, StationCommand.New(StationAction.Break));

        Assert.NotNull(State(_pasta).Error);
        Assert.False(Run(_pasta, StationCommand.New(StationAction.Dose, amount: 100)).Result.Succeeded);

        _kitchen.Receive(_pasta.Id, StationCommand.New(StationAction.Reset));
        Assert.Null(State(_pasta).Error);
        Assert.True(Run(_pasta, StationCommand.New(StationAction.Dose, amount: 100)).Result.Succeeded);
    }

    // Der Bauplan kommt alle zwei Sekunden neu. Dabei darf kein Behälter wieder voll werden.
    [Fact]
    public void ApplyingTheLayoutAgain_KeepsTheState_AndIgnoresRealDevices()
    {
        _kitchen.Apply(new KitchenLayout(1, [_pasta]));
        Run(_pasta, StationCommand.New(StationAction.Dose, amount: 100));

        _kitchen.Apply(new KitchenLayout(1, [_pasta with { Name = "Penne" }, _hob with { IsSimulated = false }]));

        Assert.Equal(200, State(_pasta).Level);
        Assert.DoesNotContain(_hob.Id, _kitchen.GetStates().Keys);
    }

    [Fact]
    public void ClosedTap_IsNoticedByTheFlowMeter_AndOnlyTheRestIsDosedAfterwards()
    {
        Do(_transporter, StationAction.TakePot);
        MovePotTo(_water);
        _kitchen.Receive(_water.Id, StationCommand.New(StationAction.Dose, amount: 1000));
        _kitchen.Advance(TimeSpan.FromSeconds(4));
        Assert.Equal((3, 6), (State(_water).Pressure, State(_water).Flow));

        _kitchen.Receive(_water.Id, StationCommand.New(StationAction.CutWater));
        _kitchen.Advance(TimeSpan.FromSeconds(4));

        var result = Assert.Single(_kitchen.TakeResults()).Result;
        Assert.Equal((false, 400), (result.Succeeded, result.Dosed));
        Assert.Contains("kein Wasser", State(_water).Error);
        Assert.Equal((0, 0), (State(_water).Pressure, State(_water).Flow));

        _kitchen.Receive(_water.Id, StationCommand.New(StationAction.Reset));
        Do(_water, StationAction.Dose, amount: 600);
        Assert.Equal(1000, _kitchen.Pot.Grams, 3);
    }

    // Auch wenn gerade niemand kocht: Eine undichte Leitung sperrt sich selbst ab.
    [Fact]
    public void Leak_ShutsTheWaterOff_EvenWhenNothingIsCooking()
    {
        _kitchen.Receive(_water.Id, StationCommand.New(StationAction.Leak));
        _kitchen.Advance(TimeSpan.FromSeconds(1));
        Assert.True(State(_water).Flow > 0);

        _kitchen.Advance(TimeSpan.FromSeconds(3));

        Assert.Contains("Leck", State(_water).Error);
        Assert.Equal((0, 0), (State(_water).Pressure, State(_water).Flow));
        Assert.False(Run(_water, StationCommand.New(StationAction.Dose, amount: 100)).Result.Succeeded);

        _kitchen.Receive(_water.Id, StationCommand.New(StationAction.Reset));
        _kitchen.Advance(TimeSpan.FromSeconds(10));
        Assert.Null(State(_water).Error);
        Assert.Equal(3, State(_water).Pressure);
    }

    // ---- Hilfen ----

    private static LayoutStation Device(
        string name, StationKind kind, double x, MeasuringUnit? unit = null, decimal? capacity = null) =>
        new(Guid.NewGuid(), name, kind, IsSimulated: true, x, Z: 0, unit, capacity);

    private StationState State(LayoutStation station) => _kitchen.GetStates()[station.Id];

    private void MovePotTo(LayoutStation target) => Do(_transporter, StationAction.MovePot, to: target.Id);

    private TimeSpan Do(LayoutStation station, StationAction action, decimal? amount = null, int? target = null, int? seconds = null, Guid? to = null)
    {
        var (result, duration) = Run(station, StationCommand.New(action, amount, target, seconds, to));
        Assert.True(result.Succeeded, result.Error);
        return duration;
    }

    // Lässt die Zeit laufen, bis das Ergebnis da ist.
    private (StationResult Result, TimeSpan Duration) Run(LayoutStation station, StationCommand command)
    {
        _kitchen.Receive(station.Id, command);
        for (var seconds = 0; seconds < 7200; seconds++)
        {
            if (_kitchen.TakeResults() is [var (id, result)])
            {
                Assert.Equal((station.Id, command.Id), (id, result.CommandId));
                return (result, TimeSpan.FromSeconds(seconds));
            }
            _kitchen.Advance(TimeSpan.FromSeconds(1));
        }
        throw new TimeoutException($"{command.Action} wurde nicht fertig.");
    }
}
