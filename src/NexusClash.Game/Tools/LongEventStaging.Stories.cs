using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>The steps of the Heir's story and of the Company's.</summary>
internal static partial class LongEventStaging
{
    /// <summary>One Side brings what they ask for, and somebody of the other looks into their suitcase.</summary>
    private static Vector3 PlayHeir(MatchController match, Vector3 place)
    {
        Attend(match, SideId.Cyan, 2, ContestOf(match)!.Parts[2].Place.ToGodot(), 1);
        Bring(match, SideId.Cyan, place, "clothes", 5);
        Bring(match, SideId.Orange, place, "steel", 5);
        match.RunTicks(70 * TickRate.TicksPerSecond);
        return place;
    }

    private static Vector3 MeetHeir(MatchController match, Vector3 place)
    {
        match.RunTicks(15 * TickRate.TicksPerSecond);
        EntityId heir = match.LastView!.Events!.Story!.Unit;
        return match.LastView.Units.FirstOrDefault(unit => unit.Id == heir)?.Position.ToGodot() ?? place;
    }

    /// <summary>A rival signs, and the viewer still can.</summary>
    private static Vector3 Sign(MatchController match, Vector3 place)
    {
        Say(match, SideId.Orange, 1);
        match.RunTicks(2 * TickRate.TicksPerSecond);
        return place;
    }

    /// <summary>What the Company built beside the viewer's HQ.</summary>
    private static Vector3 LookAtPlot(MatchController match, Vector3 place)
    {
        match.RunTicks(8 * TickRate.TicksPerSecond);
        return match.LastView!.Events!.Story!.Plots.First(plot => plot.Land == SideId.Cyan).Center.ToGodot();
    }

    private static Vector3 PlayAuction(MatchController match, Vector3 place)
    {
        foreach (SideId side in new[] { SideId.Cyan, SideId.Orange })
        {
            MatchStaging.AddGoods(match, match.GetHq(side)!.Id, StoreRole.Depot, [new GoodAmount(new DefinitionId("planks"), 30)]);
        }

        Say(match, SideId.Orange, 0);
        Say(match, SideId.Cyan, 1);
        return LookAtPlot(match, place);
    }

    private static Vector3 FetchCrate(MatchController match, Vector3 place)
    {
        match.Submit(MatchOrder.FetchFromEvent(SideId.Orange, People(match, SideId.Orange, place, 1), EventIn(match)!.Id, 0));
        match.RunTicks(6 * TickRate.TicksPerSecond);
        return place;
    }
}
