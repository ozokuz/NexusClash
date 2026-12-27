using System.Collections.Generic;
using System.Linq;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Ui.Hud.Market;

/// <summary>
/// The Goods that a Side needs first, which the small Market shows until the player stars others. They follow from what its Faction is, in this order, until there are enough:
/// <list type="number">
/// <item>what its people use up, and what does as well;</item>
/// <item>what the buildings that its Faction opens with cost, in the order of <see cref="BotPlanRecord.Opening"/>;</item>
/// <item>what the Units cost that those buildings make;</item>
/// <item>what all it can build costs, in the order of the build bar.</item>
/// </list>
/// Only Goods on the Market count, and only buildings there are in the Match mode played.
/// </summary>
public static class FirstGoods
{
    public const int Count = 5;

    /// <param name="onMarket">Every Good that has a price in this match.</param>
    public static IReadOnlyList<DefinitionId> Of(MatchConfig config, SideId side, IEnumerable<DefinitionId> onMarket)
    {
        FactionRecord faction = config.PlayedFactionOf(side);
        HashSet<DefinitionId> traded = [.. onMarket];
        DefinitionId[] opening = [.. (faction.BotPlan?.Opening ?? []).Where(faction.Buildings.Contains)];
        IEnumerable<DefinitionId?> upkeep = [faction.Upkeep?.Good, faction.Upkeep?.OtherGood];
        return
        [
            .. upkeep.OfType<DefinitionId>()
                .Concat(opening.SelectMany(building => GoodsIn(config.GetBuildingCost(building))))
                .Concat(opening.SelectMany(building => AuthoredIds.ToIds(config.Buildings.Find(building)?.Produces ?? [])).SelectMany(unit => GoodsIn(config.GetUnitBuildCost(unit))))
                .Concat(config.BuildableBy(side).SelectMany(building => GoodsIn(config.GetBuildingCost(building))))
                .Where(traded.Contains)
                .Distinct()
                .Take(Count),
        ];
    }

    private static IEnumerable<DefinitionId> GoodsIn(GoodAmounts cost) => cost.Where(each => each.Amount > 0).Select(each => each.Good);
}
