using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>
/// The Side may pay for an ear in a building of a rival that it sees (Match.Ears.cs): it then knows what lies there and what is made or studied, out of sight too, for as long as it pays.
/// Everybody can have one looked for in a building of their own, whether they know this or not.
/// </summary>
/// <param name="Most">How many ears it can have.</param>
/// <param name="Price">What one costs for each <paramref name="EverySeconds"/>, the first of them at once.</param>
/// <param name="SearchCost">What it costs to have one building looked through.</param>
public sealed record BuyEars(int Most, GoodAmounts Price, int EverySeconds, GoodAmounts SearchCost) : CardEffect
{
    internal override bool IsOfUse(MatchFacts match) => match.Mode.Stores != null && match.Sides > 1;

    internal override void RequireSane(string owner, CardTargetKind target) =>
        Require(target == CardTargetKind.OwnSide && Most > 0 && Price.Total > 0 && EverySeconds > 0 && SearchCost.Total > 0, owner);
}
