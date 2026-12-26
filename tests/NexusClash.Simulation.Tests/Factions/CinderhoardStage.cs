using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Factions;

/// <summary>The Cinderhoard against themselves.</summary>
internal sealed class CinderhoardStage : FactionStage
{
    public static Match OnFlatGround() => OnFlatGround(ShippedCinderhoard.Id, ShippedCinderhoard.Id, seed: 7);

    public static Match OnFlatGroundAgainst(DefinitionId enemy) => OnFlatGround(ShippedCinderhoard.Id, enemy, seed: 7);
}
