using System.Collections.Generic;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Systems.Orders;

/// <summary>
/// Which jobs Units can Retrain for, read from the match view and the building definitions, so a LAN
/// Guest's HUD offers what the Host's does. The match checks the Order itself.
/// </summary>
public static class RetrainJobs
{
    /// <summary>
    /// The changes of job that <paramref name="side"/>'s finished buildings in <paramref name="view"/>
    /// offer to any of <paramref name="units"/>, one for each job, in the order the buildings list them.
    /// </summary>
    public static List<RetrainRecord> OfferedTo(IEnumerable<UnitView> units, SideId side, MatchView view, MatchDefinitions definitions)
    {
        List<RetrainRecord> offered = [];
        List<UnitView> own = [.. units];
        foreach (BuildingView building in view.Buildings)
        {
            if (building.Side == side && !building.IsRemembered && building.IsUnderConstruction != true)
            {
                AddOffers(offered, own, definitions.GetBuilding(building.Definition));
            }
        }

        return offered;
    }

    /// <summary>The changes of job <paramref name="building"/> offers to any of <paramref name="units"/>, one for each job.</summary>
    public static List<RetrainRecord> OfferedAt(BuildingRecord building, IEnumerable<UnitView> units)
    {
        List<RetrainRecord> offered = [];
        AddOffers(offered, [.. units], building);
        return offered;
    }

    /// <summary>True when <paramref name="unit"/> is, or after its Orders will be, what <paramref name="change"/> starts from.</summary>
    public static bool CanTake(UnitView unit, RetrainRecord change) =>
        unit.Definition == change.From || unit.Detail?.JobAfterOrders == change.From;

    private static void AddOffers(List<RetrainRecord> offered, List<UnitView> units, BuildingRecord building)
    {
        foreach (RetrainRecord change in building.Retrains)
        {
            if (!offered.Exists(other => other.To == change.To) && units.Exists(unit => CanTake(unit, change)))
            {
                offered.Add(change);
            }
        }
    }
}
