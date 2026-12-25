using SmartHomeAutomation.Inventory.Contracts;
using SmartHomeAutomation.Kitchen.Contracts.Stations;
using SmartHomeAutomation.Simulator.Model;

namespace SmartHomeAutomation.Simulator.Tests;

public class SimulatedKitchenTests
{
    private readonly LayoutStation _water = Device("Wasser", StationKind.Water, x: 0, MeasuringUnit.Milliliter);
    private readonly LayoutStation _pasta = Device("Nudeln", StationKind.Doser, x: 1, MeasuringUnit.Gram, capacity: 300);
    private readonly LayoutStation _hob = Device("Herd", StationKind.Hob, x: 2);
    private readonly LayoutStation _transporter = Device("Band", StationKind.Transporter, x: 1, z: 0.3, width: 4);
    private readonly LayoutStation _freezer = Device("Gefrierschrank", StationKind.Freezer, x: 3);
    private readonly SimulatedKitchen _kitchen = new();

    public SimulatedKitchenTests() => _kitchen.Apply(new KitchenLayout(1, [_water, _pasta, _hob, _transporter, _freezer]));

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
        Assert.InRange(Pot.Temperature, 99, 100);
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
        Do(_transporter, StationAction.TakePot);
        Pot.Add(1000);
        while (Pot.Temperature < 100)
            Pot.Advance(1600, 1);

        Pot.Add(200);
        var afterPasta = Pot.Temperature;
        Assert.InRange(afterPasta, 80, 95);

        _kitchen.Advance(TimeSpan.FromMinutes(10));
        Assert.InRange(Pot.Temperature, 60, afterPasta - 5);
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
        Assert.Equal(500, Pot.Grams, 3);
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
        Pot.Add(1000);
        _kitchen.Receive(_hob.Id, StationCommand.New(StationAction.Heat, targetTemperature: 100, seconds: 600));
        _kitchen.Advance(TimeSpan.FromMinutes(2));

        _kitchen.StopAll();

        Assert.False(Assert.Single(_kitchen.TakeResults()).Result.Succeeded);
        Assert.Null(State(_hob).CommandId);
        var temperature = Pot.Temperature;
        _kitchen.Advance(TimeSpan.FromMinutes(1));
        Assert.True(Pot.Temperature < temperature);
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
        Assert.Equal(1000, Pot.Grams, 3);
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

    [Fact]
    public void Box_BringsTheIngredientToThePot_AndGoesBackEmpty()
    {
        Do(_transporter, StationAction.TakePot);
        MovePotTo(_hob);
        FetchPeas(300);
        Assert.Equal(new BoxState(3, 1.5, 0.3, IsFull: true, IsTipping: false), State(_transporter).Box);   // auf dem Band, vor dem Schrank

        var duration = Run(_transporter, EmptyBox()).Duration;

        Assert.Equal(300, Pot.Grams, 3);
        Assert.Equal(new BoxState(3, 1.5, 0.3, IsFull: false, IsTipping: false), State(_transporter).Box);
        Assert.InRange(duration.TotalSeconds, 15, 19);   // zweimal 1 m mit Anfahren und Bremsen, dazu 4 s kippen

        Assert.True(Run(_freezer, StationCommand.New(StationAction.Store, slot: 4)).Result.Succeeded);
        Assert.Null(State(_transporter).Box);
        Assert.Equal(ShelfGrid.Of(StationKind.Freezer, 0.4, 0.6)!.PositionOf(4).Along, State(_freezer).Shuttle!.Along, 3);
        Assert.Contains("steht nichts", Run(_freezer, StationCommand.New(StationAction.Store, slot: 4)).Result.Error);
    }

    // Der Topf bleibt stehen, der Löffel kommt zu ihm und zieht sich danach aus dem Dampf zurück.
    [Fact]
    public void SpiceRack_FillsItsSpoon_TipsItOverThePot_AndGoesBack()
    {
        var rack = Device("Karussell", StationKind.SpiceRack, x: 2.4);
        _kitchen.Apply(new KitchenLayout(1, [_hob, _transporter, rack]));
        Assert.Contains("kein Topf", Run(rack, Salt()).Result.Error);
        Do(_transporter, StationAction.TakePot);
        MovePotTo(_hob);

        _kitchen.Receive(rack.Id, Salt());
        AdvanceUntil(() => State(rack).Spoon!.Grams >= 5);
        Assert.Equal((0, 5, 0), (State(rack).Arm, State(rack).Rail, Pot.Grams));   // gefüllt wird unter den Behältern, nicht im Dampf
        AdvanceUntil(() => State(rack).Spoon!.IsPouring);
        Assert.Equal(-90, State(rack).Arm);   // der Herd ist links

        AdvanceUntil(() => !State(rack).Spoon!.IsPouring && State(rack).CommandId is null);
        Assert.True(Assert.Single(_kitchen.TakeResults()).Result.Succeeded);
        Assert.Equal(5, Pot.Grams, 3);
        AdvanceUntil(() => State(rack).Arm == Carousel.SpoonParked);
        Assert.Equal(new SpoonState(0, 0, false, false), State(rack).Spoon);

        StationCommand Salt() => SpiceFor(5, slot: 5);
    }

    // Was im Löffel liegt, ist noch nicht im Topf. Sonst fehlte es nach einem Not-Aus.
    [Fact]
    public void StoppedSpoon_KeepsItsSpice_AndTakesNoOther()
    {
        var rack = Device("Karussell", StationKind.SpiceRack, x: 2.4);
        _kitchen.Apply(new KitchenLayout(1, [_hob, _transporter, rack]));
        Do(_transporter, StationAction.TakePot);
        MovePotTo(_hob);
        _kitchen.Receive(rack.Id, SpiceFor(10, slot: 1));
        AdvanceUntil(() => State(rack).Spoon!.Grams >= 4);
        _kitchen.Receive(rack.Id, StationCommand.New(StationAction.Stop));

        Assert.Equal(0, Assert.Single(_kitchen.TakeResults()).Result.Dosed);
        Assert.Contains("anderes Gewürz", Run(rack, SpiceFor(1, slot: 2)).Result.Error);
        Assert.Equal(10, Run(rack, SpiceFor(10, slot: 1)).Result.Dosed);
        Assert.Equal(10, Pot.Grams, 3);
    }

    // Mehr, als in den Löffel passt, kommt in mehreren Fahrten.
    [Fact]
    public void MuchSugar_NeedsSeveralSpoons()
    {
        var rack = Device("Karussell", StationKind.SpiceRack, x: 2.4);
        _kitchen.Apply(new KitchenLayout(1, [_hob, _transporter, rack]));
        Do(_transporter, StationAction.TakePot);
        MovePotTo(_hob);
        _kitchen.Receive(rack.Id, SpiceFor(50, slot: 1));

        var trips = 0;
        for (var wasPouring = false; State(rack).CommandId is not null; wasPouring = State(rack).Spoon!.IsPouring)
        {
            _kitchen.Advance(TimeSpan.FromSeconds(0.25));
            Assert.InRange(State(rack).Spoon!.Grams, 0, Carousel.MaxInSpoon);
            trips += State(rack).Spoon!.IsPouring && !wasPouring ? 1 : 0;
        }
        Assert.Equal((3, 50), (trips, Math.Round(Pot.Grams, 3)));
    }

    [Fact]
    public void Spout_PoursWaterFromTheMains_AndOilFromABottle()
    {
        var spout = Device("Auslauf", StationKind.Spout, x: 1.6, MeasuringUnit.Milliliter) with { Pins = Wiring.SignalsOf(StationKind.Spout).ToDictionary(s => s, _ => 0) };
        _kitchen.Apply(new KitchenLayout(1, [_hob, _transporter, spout]));
        Do(_transporter, StationAction.TakePot);
        MovePotTo(_hob);

        var water = StationCommand.New(StationAction.Dose, amount: 1000, targetStationId: _hob.Id);
        _kitchen.Receive(spout.Id, water);
        _kitchen.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal((1, 0, 6), (State(spout).Signals![Signal.Valve], State(spout).Signals![Signal.SecondPump], State(spout).Flow));
        _kitchen.Receive(spout.Id, StationCommand.New(StationAction.CutWater));
        _kitchen.Advance(TimeSpan.FromSeconds(5));
        Assert.InRange(Assert.Single(_kitchen.TakeResults()).Result.Dosed!.Value, 300, 500);
        _kitchen.Receive(spout.Id, StationCommand.New(StationAction.Reset));

        var before = Pot.Grams;
        _kitchen.Receive(spout.Id, StationCommand.New(StationAction.Dose, amount: 50, unit: MeasuringUnit.Milliliter, slot: 2, targetStationId: _hob.Id));
        _kitchen.Advance(TimeSpan.FromSeconds(4));
        Assert.Equal((0, 100, 0), (State(spout).Signals![Signal.Valve], State(spout).Signals![Signal.SecondPump], State(spout).Flow));
        _kitchen.Advance(TimeSpan.FromSeconds(6));
        Assert.True(Assert.Single(_kitchen.TakeResults()).Result.Succeeded);
        Assert.Equal(before + 50, Pot.Grams, 3);
        Assert.Contains("kennt die Station nicht", Run(spout, StationCommand.New(StationAction.Dose, amount: 50)).Result.Error);
    }

    public static TheoryData<StationKind, Signal> TestableParts
    {
        get
        {
            var data = new TheoryData<StationKind, Signal>();
            foreach (var kind in Enum.GetValues<StationKind>())
                foreach (var part in Wiring.TestablePartsOf(kind))
                    data.Add(kind, part);
            return data;
        }
    }

    // Jedes Teil, das der Server anbietet, bewegt sich wirklich und steht danach wieder wie vorher.
    [Theory]
    [MemberData(nameof(TestableParts))]
    public void TestedPart_Moves_AndGoesBackToRest(StationKind kind, Signal part)
    {
        var device = Device("Gerät", kind, x: 2.5, width: 0.8) with { Pins = Wiring.SignalsOf(kind).ToDictionary(s => s, _ => 0) };
        if (kind == StationKind.Lift || kind.HandsOver())
            device = device with { Placement = new Placement(2.5, 0, 0, 0, 0.8, 2.3, 0.6) };   // hoch genug für mehrere Fächer
        if (kind == StationKind.Transporter)
            device = _transporter with { Pins = device.Pins };
        _kitchen.Apply(new KitchenLayout(1, kind == StationKind.Transporter ? [_hob, device] : [_hob, _transporter, device]));
        Assert.True(Run(device, Test()).Result.Succeeded);   // die Ruhestellung ist nicht immer dort, wo es nach dem Einschalten steht
        _kitchen.Advance(TimeSpan.FromSeconds(5));
        var atRest = Describe();

        _kitchen.Receive(device.Id, Test());
        var hasMoved = false;
        for (var i = 0; i < 100 && _kitchen.GetStates()[device.Id].CommandId is not null; i++)
        {
            _kitchen.Advance(TimeSpan.FromSeconds(0.5));
            hasMoved |= State(device).Signals![part] != 0 && (Describe() != atRest || kind == StationKind.Mixer);   // dass er rührt, sieht man nur am Signal
        }
        Assert.True(hasMoved);
        Assert.True(Assert.Single(_kitchen.TakeResults()).Result.Succeeded);
        Assert.Equal(atRest, Describe());

        StationCommand Test() => StationCommand.New(StationAction.Test, seconds: 2, part: part);
        string Describe() => System.Text.Json.JsonSerializer.Serialize(State(device) with { CommandId = null, Signals = null }, StationTopics.Json);
    }

    [Fact]
    public void Test_IsRefused_ForHeatAndWithCargo()
    {
        Assert.Contains("kennt die Station nicht", Run(_hob, StationCommand.New(StationAction.Test, seconds: 2, part: Signal.Heater)).Result.Error);
        var belt = StationCommand.New(StationAction.Test, seconds: 2, part: Signal.MotorStep);
        Do(_transporter, StationAction.TakePot);
        Assert.Contains("steht noch etwas", Run(_transporter, belt).Result.Error);
        MovePotTo(_hob);
        Assert.True(Run(_transporter, belt with { Id = Guid.NewGuid() }).Result.Succeeded);
        Assert.Equal(_hob.Id, Pot.At);
    }

    // Nudeln in viel Wasser: Ein Teil ist aufgesogen, der Rest fließt ab. Danach ist das Sieb wieder sauber in seinem Becken.
    [Fact]
    public void Drain_PumpsTheWaterOut_ParksAndRinses()
    {
        var drain = ApplyDrain();
        Pot.Add(1400, temperature: 80, filling: Filling.Water);
        Pot.Add(200, temperature: 80);
        _kitchen.Advance(TimeSpan.FromMinutes(5));
        Assert.InRange(Pot.Liquid, 1100, 1150);   // 350 g könnten sie aufsaugen, drei Viertel davon haben sie schon

        _kitchen.Receive(drain.Id, DrainPot());
        _kitchen.Advance(TimeSpan.FromSeconds(12));
        Assert.Equal((-90, 0.5, 1.5), (State(drain).Arm, State(drain).Strainer!.Reach, State(drain).Flow));   // der Herd ist links
        Assert.Equal((0.61, true), (State(drain).Strainer!.Height, State(drain).Strainer!.IsPumping));       // auf dem Boden des Topfs
        Assert.Equal(-0.1, State(drain).Signals![Signal.PressureSensor]);

        _kitchen.Advance(TimeSpan.FromSeconds(55));
        Assert.True(Assert.Single(_kitchen.TakeResults()).Result.Succeeded);
        Assert.InRange(Pot.Liquid, DrainArm.LeftInPot - 10, DrainArm.LeftInPot);   // die Nudeln saugen noch etwas weiter
        Assert.InRange(Pot.Grams, 500, 570);
        Assert.Equal((180, DrainArm.Parked, DrainArm.InBasin), (State(drain).Arm, State(drain).Strainer!.Reach, State(drain).Strainer!.Height));
        Assert.Equal((true, 1), (State(drain).Strainer!.IsRinsing, State(drain).Signals![Signal.Valve]));

        _kitchen.Advance(TimeSpan.FromSeconds(12));
        Assert.Equal((false, 0, 0), (State(drain).Strainer!.IsRinsing, State(drain).Signals![Signal.Valve], State(drain).Flow));
    }

    // Couscous kocht man ohne Abgießen. Dann darf auch nichts übrig bleiben.
    [Fact]
    public void Couscous_SoaksUpAllItsWater()
    {
        var pot = new Pot();
        pot.Add(350, filling: Filling.Water);
        while (pot.Temperature < 100)
            pot.Advance(1600, 1);
        pot.Add(200);
        for (var i = 0; i < 480; i++)
            pot.Advance(watt: 0, seconds: 1);

        Assert.InRange(pot.Liquid, 0, 50);
        Assert.Equal(550, pot.Grams, 3);
    }

    // Fast kochendes Wasser verdampft im Schlauch, die Pumpe saugt dann nur noch Dampf.
    [Fact]
    public void Drain_RefusesBoilingWater()
    {
        var drain = ApplyDrain();
        Pot.Add(1000, temperature: 100, filling: Filling.Water);

        Assert.Contains("zu heiß", Run(drain, DrainPot()).Result.Error);
        Pot.Add(500, temperature: 20, filling: Filling.Water);
        Assert.True(Run(drain, DrainPot()).Result.Succeeded);
    }

    [Fact]
    public void CloggedStrainer_IsNoticedByThePressure_AndWorksAfterCleaning()
    {
        var drain = ApplyDrain();
        Pot.Add(500, filling: Filling.Water);
        _kitchen.Receive(drain.Id, StationCommand.New(StationAction.Clog));

        _kitchen.Receive(drain.Id, DrainPot());
        _kitchen.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal((-0.6, 0), (State(drain).Signals![Signal.PressureSensor], State(drain).Flow));
        _kitchen.Advance(TimeSpan.FromSeconds(20));
        Assert.Contains("verstopft", Assert.Single(_kitchen.TakeResults()).Result.Error);
        Assert.Equal(500, Pot.Liquid, 3);

        _kitchen.Receive(drain.Id, StationCommand.New(StationAction.Reset));
        Assert.True(Run(drain, DrainPot()).Result.Succeeded);
        Assert.Equal(DrainArm.LeftInPot, Pot.Liquid, 3);
    }

    // Tief in die Öffnung, langsam kippen, und nur so viel, wie die Waage verlangt. Der Rest fährt im selben Behälter zurück.
    [Fact]
    public void Gripper_PoursOnlyTheAmount_FromInsideThePot()
    {
        var gripper = ApplyGripper();
        Assert.True(Run(_freezer, TakePeas()).Result.Succeeded);
        Assert.NotNull(State(_transporter).Box!.ProductId);
        Assert.True(Run(_transporter, StationCommand.New(StationAction.MoveBox, targetStationId: _hob.Id)).Result.Succeeded);

        _kitchen.Receive(gripper.Id, PourPeas(150));
        var whilePouring = new List<BoxState>();
        while (_kitchen.TakeResults() is not [{ Result.Succeeded: true }])
        {
            if (State(gripper).Gripper!.IsPouring)
                whilePouring.Add(State(gripper).Box!);
            _kitchen.Advance(TimeSpan.FromSeconds(0.1));
        }

        Assert.Equal(150, Pot.Grams, 3);
        Assert.InRange(Pot.Temperature, 0, 5);   // kam gefroren an, nicht aufgetaut
        // Der Boden der Dose ist beim Kippen unter dem Rand des Topfs, direkt über dessen Mitte.
        Assert.All(whilePouring, b => Assert.True(b.Y < _hob.Placement.Y + _hob.Placement.Height + GripperRail.PotRim && b.X == _hob.Placement.X && b.Z == _hob.Placement.Z));
        Assert.All(whilePouring, b => Assert.InRange(b.Tilt, -110, -50));   // zum Topf hin, der hinter dem Band steht
        Assert.Equal((true, 0), (State(_transporter).Box!.IsFull, State(_transporter).Box!.Tilt));

        Assert.True(Run(_transporter, StationCommand.New(StationAction.MoveBox, targetStationId: _freezer.Id)).Result.Succeeded);
        Assert.True(Run(_freezer, StationCommand.New(StationAction.Store, slot: 3, isFrozen: true)).Result.Succeeded);
        Assert.Empty(_kitchen.Boxes);
    }

    // Mitten im Schütten gestoppt: Er hält fest, was er hat, und gibt danach nur noch den Rest.
    [Fact]
    public void StoppedGripper_HoldsTheContainer_AndPoursOnlyTheRest()
    {
        var gripper = ApplyGripper();
        Run(_freezer, TakePeas());
        Run(_transporter, StationCommand.New(StationAction.MoveBox, targetStationId: _hob.Id));
        _kitchen.Receive(gripper.Id, PourPeas(300));
        while (Pot.Grams < 100)
            _kitchen.Advance(TimeSpan.FromSeconds(0.1));
        _kitchen.StopAll();
        _kitchen.TakeResults();
        Assert.True(State(gripper).Gripper!.IsClosed);

        Assert.True(Run(gripper, PourPeas(300)).Result.Succeeded);

        Assert.Equal(300, Pot.Grams, 3);
        Assert.False(State(gripper).Gripper!.IsClosed);
    }

    // Ein Shuttle holt erst die Dose, dann die Zutat, und stellt den Behälter wieder zurück.
    [Fact]
    public void Shuttle_FillsTheBox_AndPutsTheContainerBack()
    {
        var shelf = ShelfGrid.Of(StationKind.Freezer, _freezer.Placement.Width, _freezer.Placement.Height)!;
        _kitchen.Receive(_freezer.Id, StationCommand.New(
            StationAction.Fetch, amount: 60, productId: Guid.NewGuid(), unit: MeasuringUnit.Gram, isFrozen: true, slot: 2, boxSlot: 4));

        // Die Dose ist erst im Fach, dann auf dem Shuttle, dann an der Luke. Der Behälter kommt danach dran.
        var exitHeight = BeltAccess.HatchHeight(_freezer.Placement, _transporter.Placement) - _freezer.Placement.Y;
        var wasAbove = false;
        var seen = new List<(int? Taken, int? Container, bool IsPouring)>();
        while (_kitchen.TakeResults() is not [{ Result.Succeeded: true }])
        {
            var (along, height, reach, container, _, taken, _, isPouring) = State(_freezer).Shuttle!;
            if (seen.Count == 0 || seen[^1] != (taken, container, isPouring))
                seen.Add((taken, container, isPouring));
            if (reach == 1 && container is null && taken is null)
                Assert.Equal(shelf.PositionOf(4).Height, height, 3);
            // Vor der Luke (hier in der Mitte) ist eine Ablage. Darüber und darunter darf es fahren, hindurch nicht.
            var isAbove = height > exitHeight - 0.01;
            Assert.False(Math.Abs(along) < 0.05 && isAbove != wasAbove, $"Durch die Ablage bei {along}, {height}");
            wasAbove = isAbove;
            if (isPouring)
                Assert.True(State(_freezer).Box!.Y < _freezer.Placement.Y + height);   // von oben hinein
            _kitchen.Advance(TimeSpan.FromSeconds(0.1));
            Assert.True(seen.Count < 20);
        }

        Assert.Equal([(null, null, false), (4, null, false), (4, 2, false), (4, 2, true), (4, 2, false), (4, null, false)], seen);
        Assert.Null(State(_freezer).Shuttle!.Taken);
        Assert.True(State(_transporter).Box!.IsFull);
    }

    // Not-Aus, während die Dose noch im Schrank ist: Sie gilt als nie herausgeholt, und die Wiederholung gibt nichts doppelt.
    [Fact]
    public void StoppedShuttle_StartsOver_WithTheForkPulledBack()
    {
        var fetch = StationCommand.New(StationAction.Fetch, amount: 60, productId: Guid.NewGuid(), unit: MeasuringUnit.Gram, slot: 2, boxSlot: 4);
        _kitchen.Receive(_freezer.Id, fetch);
        while (State(_freezer).Shuttle is not { Container: 2, Reach: > 0.3 and < 0.7 })
            _kitchen.Advance(TimeSpan.FromSeconds(0.1));

        _kitchen.StopAll();
        _kitchen.TakeResults();

        Assert.Empty(_kitchen.Boxes);
        Assert.Equal((null, null), (State(_freezer).Shuttle!.Container, State(_freezer).Shuttle!.Taken));
        Assert.True(Run(_freezer, fetch with { Id = Guid.NewGuid() }).Result.Succeeded);
        Assert.Equal(60, Assert.Single(_kitchen.Boxes).Grams, 3);
    }

    // Ein weiter Weg dauert länger als ein kurzer. Danach richtet sich die Zeitschätzung in echt.
    [Fact]
    public void Shuttle_NeedsLongerForAFarCompartment()
    {
        var places = ShelfGrid.Of(StationKind.Freezer, _freezer.Placement.Width, _freezer.Placement.Height)!.Places;
        var fridge = _freezer with { Id = Guid.NewGuid(), Kind = StationKind.Fridge, Placement = _freezer.Placement with { Width = 2 } };
        _kitchen.Apply(new KitchenLayout(1, [_transporter, fridge]));
        var far = ShelfGrid.Of(StationKind.Fridge, 2, fridge.Placement.Height)!.Places;

        Assert.True(places < far);
        Assert.True(Fetch(far) > Fetch(far / 2) + TimeSpan.FromSeconds(1));

        TimeSpan Fetch(int slot) => Run(fridge, StationCommand.New(StationAction.Fetch, amount: 20, productId: Guid.NewGuid(), unit: MeasuringUnit.Gram, slot: slot)).Duration;
    }

    // Fächer liegen dicht an dicht im Schrank, keins doppelt und keins außerhalb.
    [Theory]
    [InlineData(StationKind.Cupboard, 1.2, 0.65, 32)]
    [InlineData(StationKind.FridgeFreezer, 0.6, 1.9, 28)]
    [InlineData(StationKind.Freezer, 0.6, 0.9, 20)]
    [InlineData(StationKind.PotStorage, 0.8, 0.86, 8)]
    public void ShelfGrid_FillsTheCupboard(StationKind kind, double width, double height, int expected)
    {
        var shelf = ShelfGrid.Of(kind, width, height)!;

        Assert.Equal(expected, shelf.Places);
        var positions = Enumerable.Range(1, shelf.Places).Select(shelf.PositionOf).ToList();
        Assert.Equal(positions.Count, positions.Distinct().Count());
        Assert.All(positions, p => Assert.True(Math.Abs(p.Along) + shelf.CellWidth / 2 <= width / 2 && p.Height + shelf.CellHeight <= height));
    }

    // Bei der Kombi liegt das Gefrierfach unten und der Kühlteil genau darüber.
    [Fact]
    public void Combination_HasTwoShelves_AndOneShuttle()
    {
        var (cold, frozen) = (ShelfGrid.Of(StationKind.FridgeFreezer, 0.6, 1.9)!, ShelfGrid.Of(StationKind.FridgeFreezer, 0.6, 1.9, isFrozen: true)!);

        Assert.Equal(16, frozen.Places);
        Assert.True(frozen.PositionOf(frozen.Places).Height + frozen.CellHeight <= cold.Bottom);
        Assert.Null(ShelfGrid.Of(StationKind.Hob, 1, 1));
    }

    [Theory]
    [InlineData(1, 3, 10, 2)]
    [InlineData(1, 10, 10, -1)]
    [InlineData(9.5, 1, 10, 1.5)]
    public void Carousel_KnowsTheShortestWay(double position, int place, int places, double expected) =>
        Assert.Equal(expected, Carousel.Distance(position, place, places), 6);

    // Oben hängt der Schrank, unten läuft das Band. Dazwischen trägt der Aufzug die volle Dose hinunter und die leere hinauf.
    [Fact]
    public void Lift_BringsTheBoxDown_AndTheEmptyOneBackUp()
    {
        var (lift, cupboard) = ApplyLiftKitchen(MotorDrive.Default);
        Do(_transporter, StationAction.TakePot);
        MovePotTo(_hob);
        Assert.Contains("nichts bereit", Run(lift, Carry(cupboard, _transporter)).Result.Error);

        Assert.True(Run(cupboard, StationCommand.New(StationAction.Fetch, 300, productId: Guid.NewGuid(), unit: MeasuringUnit.Gram, slot: 1)).Result.Succeeded);
        Assert.Equal(2.05, State(cupboard).Box!.Y);   // wartet oben an der Luke
        Assert.True(Run(lift, Carry(cupboard, _transporter)).Result.Succeeded);
        Assert.Equal(1.5, State(_transporter).Box!.Y);
        Assert.Equal(1.5, State(lift).Height);

        Assert.True(Run(_transporter, StationCommand.New(StationAction.EmptyBox, targetStationId: _hob.Id, fromStationId: lift.Id)).Result.Succeeded);
        Assert.Equal(300, Pot.Grams, 3);
        Assert.False(State(_transporter).Box!.IsFull);
        Assert.True(Run(lift, Carry(_transporter, cupboard)).Result.Succeeded);

        Assert.Equal(2.05, State(lift).Height);
        Assert.Equal(2.05, State(cupboard).Box!.Y);
        Assert.True(Run(cupboard, StationCommand.New(StationAction.Store, slot: 1)).Result.Succeeded);
        Assert.Empty(_kitchen.Boxes);
    }

    // Die Klappe ist zu, außer genau dann, wenn etwas hindurchrollt. Nichts fährt durch eine geschlossene.
    [Fact]
    public void Hatch_IsOnlyOpenWhileSomethingPassesThrough()
    {
        var (lift, cupboard) = ApplyLiftKitchen(MotorDrive.Default);
        var wall = cupboard.Placement.X - cupboard.Placement.Width / 2;
        var (open, all, before) = (0, 0, (double?)null);

        Follow(cupboard, StationCommand.New(StationAction.Fetch, 300, productId: Guid.NewGuid(), unit: MeasuringUnit.Gram, slot: 1, boxSlot: 2));
        Follow(lift, Carry(cupboard, _transporter));
        Follow(lift, Carry(_transporter, cupboard));
        Follow(cupboard, StationCommand.New(StationAction.Store, slot: 2));
        _kitchen.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(0, State(cupboard).Hatch);
        Assert.InRange((double)open / all, 0.05, 0.4);   // die meiste Zeit bleibt sie zu, auch während die Dose gefüllt wird

        void Follow(LayoutStation station, StationCommand command)
        {
            _kitchen.Receive(station.Id, command);
            while (_kitchen.TakeResults() is not [{ Result.Succeeded: true }])
            {
                _kitchen.Advance(TimeSpan.FromSeconds(0.1));
                var x = _kitchen.Boxes.SingleOrDefault()?.Position.X;
                if (x is not null && before is not null && x < wall != before < wall)
                    Assert.Equal(1, State(cupboard).Hatch);
                (before, all, open) = (x, all + 1, open + (State(cupboard).Hatch > 0 ? 1 : 0));
                Assert.True(all < 5000);
            }
        }
    }

    // Not-Aus zwischen den Stockwerken: Die Dose hängt in der Kabine, und die Wiederholung fährt von dort weiter.
    [Fact]
    public void StoppedLift_KeepsTheBox_AndContinues()
    {
        var (lift, cupboard) = ApplyLiftKitchen(MotorDrive.Default);
        Assert.True(Run(cupboard, StationCommand.New(StationAction.Fetch, 300, productId: Guid.NewGuid(), unit: MeasuringUnit.Gram, slot: 1)).Result.Succeeded);
        _kitchen.Receive(lift.Id, Carry(cupboard, _transporter));
        while (State(lift).Box is null || State(lift).Height > 1.9)
            _kitchen.Advance(TimeSpan.FromSeconds(0.2));
        _kitchen.StopAll();
        _kitchen.TakeResults();

        Assert.InRange(State(lift).Box!.Y, 1.6, 1.9);
        Assert.Equal(0, State(lift).Motor!.Speed);
        Assert.True(Run(lift, Carry(cupboard, _transporter)).Result.Succeeded);
        Assert.NotNull(State(_transporter).Box);
    }

    [Fact]
    public void WeakLift_StandsStill_WithAHeavyBox()
    {
        var (lift, cupboard) = ApplyLiftKitchen(new MotorDrive(Torque: 0.4, MaxSpeed: 0.2));
        Assert.True(Run(cupboard, StationCommand.New(StationAction.Fetch, 3000, productId: Guid.NewGuid(), unit: MeasuringUnit.Gram, slot: 1)).Result.Succeeded);

        Assert.False(Run(lift, Carry(cupboard, _transporter)).Result.Succeeded);
        Assert.Contains("Aufzug steht", State(lift).Error);
    }

    // Von unten statt von oben: Die Schiene bringt den Topf zur Luke, der Aufzug hebt ihn aufs Band.
    [Fact]
    public void PotStorage_GivesOutThePotFromThatPlace_AndTakesItBack()
    {
        var lift = Device("Aufzug", StationKind.Lift, x: 3.2) with { Placement = new Placement(3.2, 0, 0.3, 0, 0.4, 2.8, 0.4) };
        var pots = Device("Topfschrank", StationKind.PotStorage, x: 3.9) with { Placement = new Placement(3.9, 0, 0.3, 0, 0.8, 0.86, 0.6) };
        _kitchen.Apply(new KitchenLayout(1, [_hob, _transporter, lift, pots]));

        Assert.True(Run(pots, TakePot(slot: 2)).Result.Succeeded);
        Assert.Equal(0.61, Assert.Single(State(pots).Pots!).Y);   // wartet an der Luke
        Assert.True(Run(lift, Carry(pots, _transporter)).Result.Succeeded);
        Assert.Equal(1.5, Assert.Single(State(_transporter).Pots!).Y);
        MovePotTo(_hob);
        Pot.Add(500);

        MovePotTo(lift);
        Assert.Null(Pot.At);
        Assert.True(Run(lift, Carry(_transporter, pots)).Result.Succeeded);
        Assert.True(Run(pots, StationCommand.New(StationAction.Store, slot: 5)).Result.Succeeded);
        Assert.Equal((null, 0), (State(pots).Pots, State(pots).Shuttle!.Reach));

        Assert.True(Run(pots, TakePot(slot: 1)).Result.Succeeded);
        Assert.Equal(0, Pot.Grams);   // ein anderer, sauberer Topf

        static StationCommand TakePot(int slot) => StationCommand.New(StationAction.TakePot, slot: slot);
    }

    // Der Korb kommt zum Band, nicht umgekehrt: beladen, hinunter, spülen, hinauf, trocknen, ausräumen.
    [Fact]
    public void Dishwasher_TakesTheBoxIn_WashesIt_AndGivesItBack()
    {
        var dishwasher = ApplyDishwasher();
        Do(_transporter, StationAction.TakePot);
        MovePotTo(_hob);
        FetchPeas(300);
        Assert.True(Run(_transporter, StationCommand.New(StationAction.EmptyBox, targetStationId: _hob.Id, fromStationId: dishwasher.Id)).Result.Succeeded);
        Assert.True(Run(dishwasher, StationCommand.New(StationAction.Store, slot: 6)).Result.Succeeded);
        Assert.Empty(_kitchen.Boxes);
        Assert.Equal(1.5, State(dishwasher).Height);

        _kitchen.Receive(dishwasher.Id, StationCommand.New(StationAction.Wash, seconds: 120));
        _kitchen.Advance(TimeSpan.FromSeconds(60));
        Assert.Equal(0.6, State(dishwasher).Height);
        Assert.Equal((0, 1), (State(dishwasher).Signals![Signal.Door], State(dishwasher).Signals![Signal.ProgramRunning]));
        _kitchen.Advance(TimeSpan.FromSeconds(100));   // Programm vorbei, der Korb dampft oben ab
        Assert.Equal(1.5, State(dishwasher).Height);
        Assert.Empty(_kitchen.TakeResults());
        _kitchen.Advance(TimeSpan.FromSeconds(120));
        Assert.True(Assert.Single(_kitchen.TakeResults()).Result.Succeeded);

        Assert.True(Run(dishwasher, StationCommand.New(StationAction.TakeBox, slot: 6)).Result.Succeeded);
        Assert.True(Run(_transporter, StationCommand.New(StationAction.MoveBox, targetStationId: _freezer.Id)).Result.Succeeded);
        Assert.True(Run(_freezer, StationCommand.New(StationAction.Store, slot: 2)).Result.Succeeded);
        Assert.Equal(300, Pot.Grams, 3);   // der Topf auf dem Herd blieb, wo er war
        Assert.Equal(_hob.Id, Pot.At);
    }

    // Der Simulator wurde neu gestartet und hat den Topf vergessen, in der Küche steht er aber noch.
    [Fact]
    public void EmptiedPot_IsPickedUp_EvenAfterARestart()
    {
        var dishwasher = ApplyDishwasher();
        Assert.Contains("kein Topf", Run(_transporter, StationCommand.New(StationAction.MovePot, targetStationId: dishwasher.Id)).Result.Error);

        var command = StationCommand.New(StationAction.MovePot, targetStationId: dishwasher.Id, fromStationId: _hob.Id, isEmpty: true);
        Assert.True(Run(_transporter, command).Result.Succeeded);
        Assert.True(Run(dishwasher, StationCommand.New(StationAction.Store, slot: 1)).Result.Succeeded);

        Assert.Null(State(_transporter).Pots);
    }

    // Ein Topf kocht, während das Band dem anderen etwas bringt. Keiner bekommt etwas vom Inhalt des anderen.
    [Fact]
    public void TwoPots_CookAtTheSameTime()
    {
        var second = Device("Herd 2", StationKind.Hob, x: 1);
        var pots = Device("Topfschrank", StationKind.PotStorage, x: 0) with { Placement = new Placement(0, 1, 0, 0, 0.8, 0.86, 0.4) };
        _kitchen.Apply(new KitchenLayout(1, [_hob, second, _transporter, _freezer, pots]));
        foreach (var (hob, slot) in new[] { (_hob, 1), (second, 2) })
        {
            Assert.True(Run(pots, StationCommand.New(StationAction.TakePot, slot: slot)).Result.Succeeded);
            Assert.True(Run(_transporter, StationCommand.New(StationAction.MovePot, targetStationId: hob.Id)).Result.Succeeded);
        }
        Assert.Equal([_hob.Id, second.Id], State(_transporter).Pots!.Select(p => p.At));
        _kitchen.PotAt(_hob.Id)!.Add(500);

        _kitchen.Receive(_hob.Id, StationCommand.New(StationAction.Heat, targetTemperature: 90, seconds: 600));
        FetchPeas(300);
        Assert.True(Run(_transporter, StationCommand.New(StationAction.EmptyBox, targetStationId: second.Id, fromStationId: _freezer.Id)).Result.Succeeded);

        Assert.NotNull(State(_hob).CommandId);
        Assert.Equal((500, 300), (_kitchen.PotAt(_hob.Id)!.Grams, _kitchen.PotAt(second.Id)!.Grams));
        Assert.True(State(_hob).Temperature > 25 && State(second).Temperature < 15);

        // Der Mensch spült den zweiten von Hand. Danach steht dort keiner mehr.
        _kitchen.Receive(_transporter.Id, StationCommand.New(StationAction.Clear, fromStationId: second.Id));
        Assert.Equal(_hob.Id, Assert.Single(State(_transporter).Pots!).At);
    }

    [Fact]
    public void HighCupboard_WithoutALift_RefusesToFetch()
    {
        var cupboard = _freezer with { Placement = _freezer.Placement with { Y = 2 } };
        _kitchen.Apply(new KitchenLayout(1, [_hob, _transporter, cupboard]));

        Assert.Contains("kein Weg", Run(cupboard, StationCommand.New(StationAction.Fetch, 300, productId: Guid.NewGuid(), unit: MeasuringUnit.Gram, slot: 1)).Result.Error);
    }

    // Not-Aus oder Störung unterwegs: Die Wiederholung macht dort weiter und kippt nichts doppelt hinein.
    [Fact]
    public void StoppedBox_ContinuesWhereItWas()
    {
        Do(_transporter, StationAction.TakePot);
        MovePotTo(_hob);
        FetchPeas(300);
        _kitchen.Receive(_transporter.Id, EmptyBox());
        _kitchen.Advance(TimeSpan.FromSeconds(13));   // schon ausgekippt, auf dem Rückweg
        _kitchen.StopAll();
        Assert.False(Assert.Single(_kitchen.TakeResults()).Result.Succeeded);
        Assert.False(State(_transporter).Box!.IsFull);

        Assert.True(Run(_transporter, EmptyBox()).Result.Succeeded);

        Assert.Equal(300, Pot.Grams, 3);
        Assert.Equal(3, State(_transporter).Box!.X);
    }

    // Ein abgestürzter ESP32 meldet nichts mehr, also verstummt alles, was an ihm hängt. Der Rest läuft weiter.
    [Fact]
    public void CrashedController_SilencesItsDevices_UntilReset()
    {
        var controller = Device("ESP32", StationKind.Controller, x: 0);
        var pasta = _pasta with { ControllerId = controller.Id, Pins = new Dictionary<Signal, int> { [Signal.MotorSpeed] = 4, [Signal.ScaleData] = 34 } };
        _kitchen.Apply(new KitchenLayout(1, [controller, pasta, _water]));
        _kitchen.Receive(pasta.Id, StationCommand.New(StationAction.Dose, amount: 100));
        _kitchen.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal((100, 250), (State(pasta).Signals![Signal.MotorSpeed], State(pasta).Signals![Signal.ScaleData]));

        _kitchen.Receive(controller.Id, StationCommand.New(StationAction.Break));
        _kitchen.Advance(TimeSpan.FromMinutes(1));

        Assert.DoesNotContain(pasta.Id, _kitchen.GetStates().Keys);
        Assert.NotNull(State(controller).Error);
        Assert.NotNull(State(_water));
        Assert.Empty(_kitchen.TakeResults());   // niemand mehr da, der ein Ergebnis melden könnte

        _kitchen.Receive(controller.Id, StationCommand.New(StationAction.Reset));
        _kitchen.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal((null, 250), (State(pasta).CommandId, State(pasta).Level));   // Befehl vergessen, Füllstand echt
        Assert.Equal(0, State(pasta).Signals![Signal.MotorSpeed]);
    }

    [Fact]
    public void CrashedController_TurnsTheHobOff()
    {
        var controller = Device("ESP32", StationKind.Controller, x: 0);
        var hob = _hob with { ControllerId = controller.Id };
        _kitchen.Apply(new KitchenLayout(1, [controller, hob]));
        Pot.Add(1000);
        _kitchen.Receive(hob.Id, StationCommand.New(StationAction.Heat, targetTemperature: 100, seconds: 600));
        _kitchen.Advance(TimeSpan.FromMinutes(2));

        _kitchen.Receive(controller.Id, StationCommand.New(StationAction.Break));

        var temperature = Pot.Temperature;
        _kitchen.Advance(TimeSpan.FromMinutes(1));
        Assert.True(Pot.Temperature < temperature);
    }

    // So findet man ein Leck an den Leitungen: Das Ventil ist zu, und der Durchflussmesser zählt trotzdem.
    [Fact]
    public void Leak_ShowsOnTheWires()
    {
        var water = _water with { Pins = Wiring.SignalsOf(StationKind.Water).ToDictionary(s => s, _ => 0) };
        _kitchen.Apply(new KitchenLayout(1, [water]));
        _kitchen.Receive(water.Id, StationCommand.New(StationAction.Leak));
        _kitchen.Advance(TimeSpan.FromSeconds(1));

        var signals = State(water).Signals!;
        Assert.Equal(0, signals[Signal.Valve]);
        Assert.True(signals[Signal.FlowMeter] > 0);
    }

    // Auftauen kostet viel Wärme. Wer das vergisst, wundert sich in der echten Küche, warum es so lange dauert.
    [Fact]
    public void FrozenFood_CoolsMuchMoreThanTheSameAmountFromTheCupboard()
    {
        var (warm, frozen) = (BoilingPot(), BoilingPot());

        warm.Add(200);
        frozen.Add(200, temperature: -18);

        Assert.InRange(warm.Temperature - frozen.Temperature, 12, 25);

        var icy = new Pot();
        icy.Add(500, temperature: -18);
        Assert.Equal(0, icy.Temperature);
        icy.Advance(1600, seconds: 60);
        Assert.Equal(0, icy.Temperature);   // taut noch
        icy.Advance(1600, seconds: 120);
        Assert.True(icy.Temperature > 5);
    }

    // Ein Topf fährt nicht quer durch die Küche, sondern zum Band, daran entlang und wieder herunter. Und nie von selbst: Auf dem Band
    // bewegt ihn das Band, daneben der Schieber, der ihn mit seinem Magneten berührt.
    [Fact]
    public void Pot_IsAlwaysMovedBySomething()
    {
        Do(_transporter, StationAction.TakePot);
        MovePotTo(_water);
        _kitchen.Receive(_transporter.Id, StationCommand.New(StationAction.MovePot, targetStationId: _hob.Id, fromStationId: _water.Id));

        var (before, fastest) = (Pot.Position, 0.0);
        while (_kitchen.TakeResults() is not [{ Result.Succeeded: true }])
        {
            _kitchen.Advance(TimeSpan.FromSeconds(0.1));
            var (position, state) = (Pot.Position, State(_transporter));
            var slider = state.Slider!;
            if (position.Z != before.Z)
            {
                Assert.True(slider.IsHolding, $"Bei {position} schiebt niemand");
                Assert.Equal(before.X, position.X, 6);                             // erst quer, dann längs
                Assert.Equal(position.X - _transporter.Placement.X, slider.Along, tolerance: 0.01);
                Assert.Equal(BeltSlider.Home - (position.Z - 0.3) - BeltSlider.PotRadius, slider.Reach, tolerance: 0.01);   // der Magnet liegt am Topf an
            }
            if (position.X != before.X)
                Assert.Equal(0.3, position.Z);
            fastest = Math.Max(fastest, state.Motor!.Speed);
            before = position;
        }

        Assert.Equal(0.2, fastest);
        Assert.Equal(1, State(_transporter).Motor!.LoadKg);   // leerer Topf
        Assert.Equal((2, 0, _hob.Id), (Pot.Position.X, Pot.Position.Z, Pot.At));
        Assert.Equal((false, 0), (State(_transporter).Slider!.IsHolding, State(_transporter).Slider!.Reach));
    }

    // In den Korb kommt alles kopfüber, sonst bliebe Wasser darin stehen. Gedreht wird oben, wo Platz ist.
    [Fact]
    public void TurningArm_PutsThePotUpsideDownIntoTheRack()
    {
        var dishwasher = ApplyDishwasher();
        Do(_transporter, StationAction.TakePot);
        MovePotTo(dishwasher);
        _kitchen.Receive(dishwasher.Id, StationCommand.New(StationAction.Store, slot: 1));

        var (tilt, turnedAt) = (0.0, new List<double>());
        while (_kitchen.TakeResults() is not [{ Result.Succeeded: true }])
        {
            _kitchen.Advance(TimeSpan.FromSeconds(0.1));
            if (_kitchen.Pots.SingleOrDefault() is not { } pot)
                continue;
            if (pot.Tilt != tilt)
                turnedAt.Add(pot.Position.Y);
            tilt = pot.Tilt;
        }

        Assert.Equal(180, tilt);
        Assert.All(turnedAt, y => Assert.True(y > 1.5 + 0.2));
        Assert.Empty(_kitchen.Pots);
    }

    // Damit nichts überschwappt: langsam anfahren, vor dem Ziel bremsen, genau dort stehen bleiben.
    [Fact]
    public void Belt_AcceleratesGently_AndBrakesInTime()
    {
        var motor = new Motor();
        var (position, speeds) = (0.0, new List<double>());
        while (position < 1 && speeds.Count < 1000)
        {
            position += motor.Move(MotorDrive.Default, MotorLoad.OnBelt(2, length: 3), loadKg: 2, distance: 1 - position, seconds: 0.05);
            speeds.Add(motor.Speed);
        }

        Assert.Equal(1, position, 6);
        Assert.Equal(0, speeds[^1]);
        Assert.Equal(0.2, speeds.Max(), 6);
        var jumps = speeds.Prepend(0).Zip(speeds, (before, after) => after - before).ToList();
        Assert.True(jumps.Max() <= 0.2 * 0.05 + 1e-9);
        Assert.True(jumps.Min() >= -0.03, $"Ruckartig gebremst: {jumps.Min()}");
    }

    [Fact]
    public void WeakMotor_StallsWithAFullPot_ButMovesAnEmptyOne()
    {
        var weak = _transporter with { Drive = new MotorDrive(Torque: 0.4, MaxSpeed: 0.2) };
        _kitchen.Apply(new KitchenLayout(1, [_water, _pasta, _hob, weak, _freezer]));
        Do(_transporter, StationAction.TakePot);
        MovePotTo(_water);
        Do(_water, StationAction.Dose, amount: 5000);

        var result = Run(_transporter, StationCommand.New(StationAction.MovePot, targetStationId: _hob.Id, fromStationId: _water.Id)).Result;

        Assert.False(result.Succeeded);
        Assert.Contains("Motor", State(_transporter).Error);
        Assert.Equal(0, State(_transporter).Motor!.Speed);
    }

    // Der Planer verlässt sich auf MaxLoad, der Simulator auf Acceleration. Beide müssen dieselbe Grenze sehen.
    [Theory]
    [InlineData(0.4, 2.4)]
    [InlineData(1, 2.4)]
    [InlineData(5, 6)]
    public void MaxLoad_IsExactlyWhereTheMotorStalls(double torque, double length)
    {
        var drive = new MotorDrive(torque, MaxSpeed: 0.2);
        foreach (var loadOf in new Func<double, MotorLoad>[] { kg => MotorLoad.OnBelt(kg, length), MotorLoad.InLift })
        {
            var limit = drive.MaxLoad(loadOf);

            Assert.True(limit > 1);
            Assert.False(drive.IsOverloaded(loadOf(limit - 0.01)));
            Assert.True(drive.IsOverloaded(loadOf(limit + 0.01)));
        }
    }

    [Theory]
    [InlineData(0, 1.5, 0.5, 1, 0)]     // längs zu X: am Ende ist Schluss
    [InlineData(90, 0.5, -0.7, 0, -0.7)]   // gedreht läuft es nach hinten
    public void BeltTrack_FindsTheClosestPoint(int rotation, double x, double z, double expectedX, double expectedZ)
    {
        var (beltX, beltZ) = new BeltTrack(0, 0, Width: 2, rotation).ClosestTo(x, z);

        Assert.Equal(expectedX, beltX, 6);
        Assert.Equal(expectedZ, beltZ, 6);
    }

    // ---- Hilfen ----

    // Aufzug am rechten Ende des Bands, daneben hängt ein Schrank in 2 m Höhe.
    private (LayoutStation Lift, LayoutStation Cupboard) ApplyLiftKitchen(MotorDrive drive)
    {
        var lift = Device("Aufzug", StationKind.Lift, x: 3.2) with { Placement = new Placement(3.2, 0, 0.3, 0, 0.4, 2.8, 0.4), Drive = drive };
        var cupboard = Device("Schrank", StationKind.Cupboard, x: 3.8) with { Placement = new Placement(3.8, 2, 0.3, 0, 0.8, 0.6, 0.4) };
        _kitchen.Apply(new KitchenLayout(1, [_water, _hob, _transporter, lift, cupboard]));
        return (lift, cupboard);
    }

    private LayoutStation ApplyDishwasher()
    {
        var dishwasher = Device("Spülmaschine", StationKind.Dishwasher, x: 0.5) with
        {
            Placement = new Placement(0.5, 0.3, 0, 0, 0.5, 1.5, 0.5), Pins = Wiring.SignalsOf(StationKind.Dishwasher).ToDictionary(s => s, _ => 0)
        };
        _kitchen.Apply(new KitchenLayout(1, [_hob, _transporter, _freezer, dishwasher]));
        return dishwasher;
    }

    // Greifer über Herd und Band, der Topf steht schon auf dem Herd.
    private LayoutStation ApplyGripper()
    {
        var gripper = Device("Greifer", StationKind.Gripper, x: 2) with { Placement = new Placement(2, 2.1, 0.15, 0, 1, 0.1, 0.5) };
        _kitchen.Apply(new KitchenLayout(1, [_hob, _transporter, _freezer, gripper]));
        Do(_transporter, StationAction.TakePot);
        MovePotTo(_hob);
        return gripper;
    }

    // Abgießer rechts neben dem Herd, der Topf steht schon darauf.
    private LayoutStation ApplyDrain()
    {
        var drain = Device("Abgießer", StationKind.Drain, x: 2.5, width: 0.1) with { Pins = Wiring.SignalsOf(StationKind.Drain).ToDictionary(s => s, _ => 0) };
        _kitchen.Apply(new KitchenLayout(1, [_hob, _transporter, drain]));
        Do(_transporter, StationAction.TakePot);
        MovePotTo(_hob);
        return drain;
    }

    private StationCommand SpiceFor(decimal grams, int slot) =>
        StationCommand.New(StationAction.Dose, amount: grams, unit: MeasuringUnit.Gram, slot: slot, targetStationId: _hob.Id);

    private void AdvanceUntil(Func<bool> condition)
    {
        for (var i = 0; i < 1000 && !condition(); i++)
            _kitchen.Advance(TimeSpan.FromSeconds(0.1));
        Assert.True(condition());
    }

    private StationCommand DrainPot() => StationCommand.New(StationAction.Drain, targetStationId: _hob.Id);

    private static StationCommand TakePeas() => StationCommand.New(
        StationAction.TakeContainer, amount: 1500, productId: Guid.NewGuid(), unit: MeasuringUnit.Gram, isFrozen: true, slot: 3);

    private StationCommand PourPeas(decimal grams) =>
        StationCommand.New(StationAction.EmptyBox, amount: grams, unit: MeasuringUnit.Gram, targetStationId: _hob.Id);

    private static StationCommand Carry(LayoutStation from, LayoutStation to) =>
        StationCommand.New(StationAction.Carry, fromStationId: from.Id, targetStationId: to.Id);

    private static Pot BoilingPot()
    {
        var pot = new Pot();
        pot.Add(1000);
        while (pot.Temperature < 100)
            pot.Advance(1600, 1);
        return pot;
    }

    private void FetchPeas(decimal grams) => Assert.True(Run(_freezer,
        StationCommand.New(StationAction.Fetch, amount: grams, productId: Guid.NewGuid(), unit: MeasuringUnit.Gram, isFrozen: true, slot: 2)).Result.Succeeded);

    private StationCommand EmptyBox() =>
        StationCommand.New(StationAction.EmptyBox, targetStationId: _hob.Id, fromStationId: _freezer.Id);


    private static LayoutStation Device(
        string name, StationKind kind, double x, MeasuringUnit? unit = null, decimal? capacity = null, double z = 0, double width = 0.4) =>
        new(Guid.NewGuid(), name, kind, IsSimulated: true, new Placement(x, 0.9, z, 0, width, 0.6, 0.4), unit, capacity);

    private StationState State(LayoutStation station) => _kitchen.GetStates()[station.Id];

    // Der eine Topf in Tests, die nur einen brauchen.
    private Pot Pot => _kitchen.Pots.SingleOrDefault() ?? _kitchen.PotAt(_hob.Id)!;

    private void MovePotTo(LayoutStation target) =>
        Assert.True(Run(_transporter, StationCommand.New(StationAction.MovePot, targetStationId: target.Id, fromStationId: Pot.At)).Result.Succeeded);

    private TimeSpan Do(LayoutStation station, StationAction action, decimal? amount = null, int? target = null, int? seconds = null)
    {
        var (result, duration) = Run(station, StationCommand.New(action, amount, target, seconds));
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
