using System.Collections.Generic;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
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
    /// offer to any of <paramref name="units"/>, one for each job, in the order the buildings list them, at the lowest price now.
    /// </summary>
    public static List<RetrainOffer> OfferedTo(IEnumerable<UnitView> units, SideId side, MatchView view, MatchDefinitions definitions)
    {
        List<RetrainOffer> offered = [];
        List<UnitView> own = [.. units];
        foreach (BuildingView building in view.Buildings)
        {
            if (building.Side == side && !building.IsRemembered && building.IsUnderConstruction != true)
            {
                foreach (RetrainRecord change in OfferedAt(definitions.GetBuilding(building.Definition), own))
                {
                    AddOffer(offered, change, building.Detail?.RetrainDiscount ?? 0f);
                }
            }
        }

        return offered;
    }

    private static void AddOffer(List<RetrainOffer> offered, RetrainRecord change, float discount)
    {
        int at = offered.FindIndex(other => other.Change.To == change.To);
        if (at < 0)
        {
            offered.Add(new RetrainOffer(change, discount));
        }
        else if (discount > offered[at].Discount)
        {
            offered[at] = new RetrainOffer(change, discount);
        }
    }

    /// <summary>The changes of job <paramref name="building"/> offers to any of <paramref name="units"/>, one for each job.</summary>
    public static List<RetrainRecord> OfferedAt(BuildingRecord building, IEnumerable<UnitView> units)
    {
        List<RetrainRecord> offered = [];
        List<UnitView> own = [.. units];
        foreach (RetrainRecord change in building.Retrains)
        {
            if (!offered.Exists(other => other.To == change.To) && own.Exists(unit => CanTake(unit, change)))
            {
                offered.Add(change);
            }
        }

        return offered;
    }

    /// <summary>True when <paramref name="unit"/> is, or after its Orders will be, what <paramref name="change"/> starts from.</summary>
    public static bool CanTake(UnitView unit, RetrainRecord change) =>
        unit.Definition == change.From || unit.Detail?.JobAfterOrders == change.From;
}

/// <summary>A change of job on offer, with the share a Hero takes off its price in the building where it is cheapest; 0 at full price.</summary>
public readonly record struct RetrainOffer(RetrainRecord Change, float Discount)
{
    /// <summary>What it costs there now.</summary>
    public GoodAmounts Cost => CheaperRetraining.CostOf(Change.Cost, Discount);
}
