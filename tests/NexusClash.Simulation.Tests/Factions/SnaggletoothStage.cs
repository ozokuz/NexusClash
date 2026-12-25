using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>The Snaggletooths against themselves.</summary>
internal sealed class SnaggletoothStage : FactionStage
{
    public static Match OnFlatGround() => OnFlatGround(ShippedSnaggletooths.Id, ShippedSnaggletooths.Id, seed: 7);
}
