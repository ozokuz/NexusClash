using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Systems.Lan;

namespace NexusClash.Player;

/// <summary>Hotkeys of the selected production building.</summary>
public sealed partial class HumanPlayerInput
{
    private ProductionBuilding? GetSelectedPlayerProductionBuilding()
    {
        if (_selection.HasUnitSelection)
        {
            return null;
        }

        Building? building = _selection.SelectedBuilding;
        if (building == null || !building.IsAlive || !building.IsOperational || building.Side != SelectableSide)
        {
            return null;
        }

        return building.ProductionBuilding;
    }

    /// <summary>Queues the Unit in <paramref name="place"/> among those <paramref name="factory"/> makes; false when it makes no such Unit.</summary>
    private bool QueueUnitOn(ProductionBuilding factory, int place, MatchController match) =>
        IsReadyForOrders() && factory.ProducedIn(match) is var produced && place < produced.Count && factory.EnqueueUnit(produced[place], match);

    private bool TogglePauseOn(ProductionBuilding factory, MatchController match)
    {
        if (!IsReadyForOrders())
        {
            return false;
        }

        factory.TogglePaused(match);
        return true;
    }

    /// <summary>False while a LAN match still waits for its players.</summary>
    private bool IsReadyForOrders() => LanSession.From(this) is not { IsLanMatch: true, IsGameplayReady: false };
}
