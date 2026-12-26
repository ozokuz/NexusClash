using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>What an id stands for.</summary>
public static partial class Observer
{
    /// <summary><paramref name="id"/> when the viewer sees that Deposit or its Team found it; otherwise none.</summary>
    private static EntityId KnownDeposit(Match match, EntityId id, SideId? viewer)
    {
        if (id.IsNone || !match.TryGetDeposit(id, out _))
        {
            return EntityId.None;
        }

        FogOfWar fog = match.Fog;
        return viewer is not SideId side || !fog.Enabled || fog.IsDepositVisible(side, id) || fog.TeamOf(side).HasDiscoveredDeposit(id)
            ? id
            : EntityId.None;
    }

    private static DefinitionId? DefinitionOf(Match match, EntityId id)
    {
        if (match.TryGetUnit(id, out UnitState unit))
        {
            return unit.Definition;
        }

        return match.TryGetBuilding(id, out BuildingState building) ? building.Definition : null;
    }
}
