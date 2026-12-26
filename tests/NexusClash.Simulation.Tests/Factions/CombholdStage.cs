using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>The Combhold against the Clankers. Their HQ is told not to spend Honey on arrivals, so that what a test stages stays.</summary>
internal sealed class CombholdStage : FactionStage
{
    public static Match OnFlatGround(int seed = 7)
    {
        Match match = OnFlatGround(ShippedCombhold.Id, TestFactions.Clankers, seed);
        TestOrders.OnBuilding(match, MatchOrderKind.SetPaidArrivals, SideId.Cyan, match.Buildings[0].Id, 0);
        return match;
    }
}
