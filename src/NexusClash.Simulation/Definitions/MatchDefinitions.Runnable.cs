using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>Which recipes can ever run in a match, given what its Map holds.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>
    /// The recipes of <paramref name="mode"/> whose factory can be paid for and whose inputs can all be had on a Map with Deposits of
    /// <paramref name="mapGoods"/>. It works step by step from those Goods and what Sides start with, and stops when a step adds nothing.
    /// Where the <paramref name="mode"/> has a Market, everything it trades can be bought from the start, and nothing else can: the rest
    /// is what the <paramref name="played"/> Factions make. A Trader may bring other Goods, but nobody can plan on that.
    /// In any other mode it counts what every Faction of the catalogue can make, not only those in the match: a Side buys what it can't make
    /// itself, such as the Mana for a Nexus Core. A Good that no Faction can make there isn't for sale either.
    /// What is paid in place of another Good by <paramref name="swaps"/> is what Sides start with and what buildings cost.
    /// </summary>
    private HashSet<DefinitionId> RunnableRecipes(MatchModeRecord mode, HashSet<DefinitionId> played, HashSet<DefinitionId> mapGoods, ValueList<CostSwap> swaps)
    {
        bool hasMarket = mode.Economy != null;
        HashSet<DefinitionId> goods = [.. mapGoods, .. Goods.Where(good => hasMarket && good.IsOnMarket).Select(good => good.Id)];
        AddGoods(goods, CostSwap.In(mode.OpeningGoods, swaps));
        HashSet<DefinitionId> placeable = [.. mode.Buildings, .. BuildingsOfGlades(mode.Glades), .. (mode.Events?.Stories ?? []).SelectMany(story => story.Buildings)];
        foreach (FactionRecord faction in Factions.Where(faction => !hasMarket || played.Contains(faction.Id)))
        {
            AddGoods(goods, CostSwap.In(faction.OpeningGoods, swaps));
            AddGood(goods, faction.Wreckage?.Good);
            AddGood(goods, faction.Oaths?.Good);
            AddGood(goods, faction.UnusedGoodsBecome);
            placeable.UnionWith(faction.Buildings);
            placeable.Add(faction.Hq);
        }

        BuildingRecord[] buildings = [.. Buildings.Where(building => placeable.Contains(building.Id))];
        HashSet<DefinitionId> runnable = [];
        int before;
        do
        {
            before = goods.Count + runnable.Count;
            foreach (BuildingRecord building in buildings.Where(building => HasAll(goods, CostSwap.In(building.Cost, swaps))))
            {
                AddGood(goods, building.GathersAroundDeposits ? building.StationGood : null);
                AddGood(goods, mode.Weather != null ? building.KnowHow?.Crop?.Good : null);
                foreach (FactoryRecipeRecord recipe in RecipesOf(building.Id))
                {
                    if (recipe.IsPartOf(mode)
                        && (recipe.OnDeposit is not DefinitionId deposit || mapGoods.Contains(deposit))
                        && HasAll(goods, recipe.Inputs))
                    {
                        runnable.Add(recipe.Id);
                        AddGoods(goods, recipe.Outputs);
                    }
                }
            }
        }
        while (goods.Count + runnable.Count > before);

        return runnable;
    }
}
