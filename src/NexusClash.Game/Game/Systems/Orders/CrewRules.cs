using System.Collections.Generic;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Systems.Orders;

/// <summary>
/// Which Units can go into a building to crew it, or as the Hero whose home it is, read from the match view and the building definitions, so a LAN
/// Guest is offered what the Host is. The match checks the Order itself.
/// </summary>
public static class CrewRules
{
    /// <summary>True when <paramref name="unit"/> can join a crew of its Side's <paramref name="building"/>, which it may have bought from another Faction: as what it is now, or for a <paramref name="queued"/> Order as what its Orders will make it.</summary>
    public static bool CanJoin(UnitView unit, BuildingRecord building, MatchDefinitions definitions, FactionRecord owner, bool queued = false) =>
        definitions.CrewMemberOf(owner, building, JobFor(unit, queued)) != null;

    /// <summary>True when <paramref name="unit"/> is the Hero whose home <paramref name="building"/> is.</summary>
    public static bool IsHomeOf(UnitView unit, BuildingRecord building) =>
        building.HeroHome is HeroHomeRecord home && home.Hero == (unit.Detail?.Hero?.Hero ?? unit.Definition);

    /// <summary>True for a Hero that has left its body and still needs Goods to rebuild it.</summary>
    public static bool IsOnFoot(UnitView unit) => unit.Detail?.Hero is { GoodsToRebuild: > 0 };

    /// <summary>What <paramref name="unit"/> is when it takes an Order: its job now, or for a <paramref name="queued"/> one the job its Orders will give it.</summary>
    public static DefinitionId JobFor(UnitView unit, bool queued) => queued ? unit.Detail?.JobAfterOrders ?? unit.Definition : unit.Definition;

    /// <summary>True when <paramref name="building"/> is a finished one of <paramref name="side"/> with a place left that one of <paramref name="units"/> can take now. A Hero has no use for one until it is hurt or on foot.</summary>
    public static bool HasPlaceFor(IReadOnlyList<UnitView> units, SideId side, FactionRecord faction, BuildingView building, MatchDefinitions definitions)
    {
        if (building.Side != side || building.IsRemembered || building.IsUnderConstruction == true || building.IsDeconstructing == true
            || building.Detail?.Interior is not { IsClosed: false } interior || interior.Units.Count >= interior.Places)
        {
            return false;
        }

        BuildingRecord record = definitions.GetBuilding(building.Definition);
        foreach (UnitView unit in units)
        {
            if (CanJoin(unit, record, definitions, faction) || (IsHomeOf(unit, record) && (unit.Hp < unit.MaxHp || IsOnFoot(unit))))
            {
                return true;
            }
        }

        return false;
    }
}
