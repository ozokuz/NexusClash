using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The Side may make its second HQ a colony (Match.Colonies.cs), which has a Tier of its own from the first on, and what is nearer to it than to the others goes by that. One closed way of a fork can be
/// open there.
/// </summary>
/// <param name="People">For how many people the needs of its next Tier count at least, however few are there.</param>
public sealed record FoundColony(int People) : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.Mode.Tiers != null && match.Factions.Any(faction => match.Definitions.Buildings.Any(building => building.IsHq && faction.CanPlace(building.Id)));

    internal override void RequireSane(string owner, CardTargetKind target) => Require(target == CardTargetKind.OwnSide && People > 0, owner);
}
