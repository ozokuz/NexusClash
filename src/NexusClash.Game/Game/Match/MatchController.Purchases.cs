using System;
using System.Linq;
using NexusClash.Factions.Rules;
using NexusClash.Simulation.Goods;

namespace NexusClash.Match;

public sealed partial class MatchController
{
    /// <summary>
    /// What paying <paramref name="cost"/> would do to the player's Side by its Faction's rules, a line for each;
    /// empty when no rule cares, for a price that is free or can't be paid, and for a Spectator. A price asked several
    /// <paramref name="times"/> counts as often as the Side can pay it.
    /// </summary>
    public string DescribePurchase(GoodAmounts cost, int times = 1)
    {
        if (cost.IsEmpty || ControlledSide is not { } side || Config == null || Definitions == null
            || LastView?.SideOf(side)?.Goods is not GoodAmounts available || !available.Covers(cost))
        {
            return string.Empty;
        }

        int paid = cost.Min(good => Math.Min(times, available[good.Good] / good.Amount));
        GoodAmounts total = [.. cost.Select(good => good with { Amount = good.Amount * paid })];
        return string.Join("\n", Config.RulesOf(side).Select(rule => rule.DescribePurchase(available, total, Definitions.Goods)).OfType<string>());
    }
}
