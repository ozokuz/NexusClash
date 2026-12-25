using System.Linq;
using NexusClash.Factions.Rules;
using NexusClash.Simulation.Goods;

namespace NexusClash.Match;

public sealed partial class MatchController
{
    /// <summary>
    /// What paying <paramref name="cost"/> would do to the player's Side by its Faction's rules, a line for each;
    /// empty when no rule cares, for a price that is free or can't be paid, and for a Spectator.
    /// </summary>
    public string DescribePurchase(GoodAmounts cost)
    {
        if (cost.IsEmpty || ControlledSide is not { } side || Config == null || Definitions == null
            || LastView?.SideOf(side)?.Goods is not GoodAmounts available || !available.Covers(cost))
        {
            return string.Empty;
        }

        return string.Join("\n", Config.RulesOf(side).Select(rule => rule.DescribePurchase(available, cost, Definitions.Goods)).OfType<string>());
    }
}
