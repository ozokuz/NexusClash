using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>The Blackquill against the Clankers.</summary>
internal sealed class BlackquillStage : FactionStage
{
    public static Match OnFlatGround(int seed = 7) => OnFlatGround(ShippedBlackquill.Id, TestFactions.Clankers, seed);
}
