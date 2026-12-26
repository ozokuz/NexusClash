using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>The Gorrakai against themselves.</summary>
internal sealed class GorrakaiStage : FactionStage
{
    public static Match OnFlatGround(int seed = 7) => OnFlatGround(ShippedGorrakai.Id, ShippedGorrakai.Id, seed);

    /// <summary>A match in which Cyan has sworn <paramref name="oath"/>, on the first Map seed that offers it.</summary>
    public static Match Sworn(DefinitionId oath)
    {
        for (int seed = 1; ; seed++)
        {
            Match match = OnFlatGround(seed);
            Building(match, ShippedGorrakai.MootStone);
            match.Step();
            if (TestMatches.Order(match, SideId.Cyan, MatchOrder.Choose(SideId.Cyan, oath)).Succeeded)
            {
                return match;
            }
        }
    }
}
