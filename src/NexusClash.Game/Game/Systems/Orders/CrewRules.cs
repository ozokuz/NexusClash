using System.Collections.Generic;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Systems.Orders;

/// <summary>
/// Which Units can crew a building, read from the match view and the building definitions, so a LAN
/// Guest is offered what the Host is. The match checks the Order itself.
/// </summary>
public static class CrewRules
{
    /// <summary>True when <paramref name="unit"/> can join a crew of <paramref name="building"/>: as what it is now, or for a <paramref name="queued"/> Order as what its Orders will make it.</summary>
    public static bool CanJoin(UnitView unit, BuildingRecord building, bool queued = false) =>
        building.Crew?.MemberOf(JobFor(unit, queued)) != null;

    /// <summary>What <paramref name="unit"/> is when it takes an Order: its job now, or for a <paramref name="queued"/> one the job its Orders will give it.</summary>
    public static DefinitionId JobFor(UnitView unit, bool queued) => queued ? unit.Detail?.JobAfterOrders ?? unit.Definition : unit.Definition;

    /// <summary>True when <paramref name="building"/> is a finished one of <paramref name="side"/> with a place left that one of <paramref name="units"/> can take now.</summary>
    public static bool HasPlaceFor(IReadOnlyList<UnitView> units, SideId side, BuildingView building, MatchDefinitions definitions)
    {
        if (building.Side != side || building.IsRemembered || building.IsUnderConstruction == true || building.IsDeconstructing == true
            || building.Detail?.Interior is not { CrewSpeed: not null, IsClosed: false } interior || interior.Units.Count >= interior.Places)
        {
            return false;
        }

        BuildingRecord record = definitions.GetBuilding(building.Definition);
        foreach (UnitView unit in units)
        {
            if (CanJoin(unit, record))
            {
                return true;
            }
        }

        return false;
    }
}
