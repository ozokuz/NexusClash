using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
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

    /// <summary>Queues the Unit <paramref name="key"/> stands for on the selected factory; false when none is selected or it makes no such Unit.</summary>
    private bool QueueUnitOnSelectedFactory(Key key, MatchController match)
    {
        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return false;
        }

        ProductionBuilding? factory = GetSelectedPlayerProductionBuilding();
        if (factory == null || !ControlBindings.TryGetUnitForKey(key, factory.ProducedIn(match), out DefinitionId type))
        {
            return false;
        }

        return factory.EnqueueUnit(type, match);
    }

    private bool TogglePauseOnSelectedFactory(MatchController match)
    {
        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return false;
        }

        ProductionBuilding? factory = GetSelectedPlayerProductionBuilding();
        if (factory == null)
        {
            return false;
        }

        factory.TogglePaused(match);
        return true;
    }
}
