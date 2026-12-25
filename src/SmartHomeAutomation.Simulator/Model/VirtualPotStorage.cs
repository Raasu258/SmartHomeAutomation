using SmartHomeAutomation.Kitchen.Contracts.Stations;

namespace SmartHomeAutomation.Simulator.Model;

// Der Topfschrank: saubere Töpfe in großen Fächern, mit demselben Shuttle wie in den anderen Schränken.
//
//   TakePot:  Topf aus seinem Fach zur Luke bringen → hinausschieben, aufs Band oder zum Aufzug
//   Store:    Topf hereinholen und in ein freies Fach stellen
//
// In welchem Fach einer steht, weiß die Steuerung (Station.Vessels).
internal sealed class VirtualPotStorage(LayoutStation layout, SimulatedKitchen kitchen) : VirtualShelf(layout, kitchen)
{
    protected override bool CanDo(StationCommand command) => command is { Action: StationAction.TakePot or StationAction.Store, Slot: > 0 };

    protected override void PlanTake(StationCommand command)
    {
        var pot = new Pot();
        ThenBringOut(pot, command.Slot!.Value, isFrozen: false);
        ThenPushOut(pot);
    }
}
