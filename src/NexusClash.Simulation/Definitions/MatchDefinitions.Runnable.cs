using System.Collections.Generic;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>Which recipes can ever run in a match, given what its Map holds.</summary>
public sealed partial class MatchDefinitions
{
    /// <summary>
    /// The recipes of <paramref name="mode"/> whose factory can be paid for and whose inputs can all be had on a Map with Deposits of
    /// <paramref name="mapGoods"/>. It works step by step from those Goods and what Sides start with, and stops when a step adds nothing.
    /// It counts what every Faction of the catalogue can make, not only those in the match: a Side buys what it can't make
    /// itself, such as the Mana for a Nexus Core. A Good that no Faction can make there isn't for sale either.
    /// </summary>
    private HashSet<DefinitionId> RunnableRecipes(MatchModeRecord mode, HashSet<DefinitionId> mapGoods)
    {
        HashSet<DefinitionId> goods = [.. mapGoods];
        HashSet<DefinitionId> placeable = [.. mode.Buildings];
        foreach (FactionRecord faction in Factions)
        {
            AddGoods(goods, faction.OpeningGoods);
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
            foreach (BuildingRecord building in buildings.Where(building => HasAll(goods, building.Cost)))
            {
                AddGood(goods, building.GathersAroundDeposits ? building.StationGood : null);
                foreach (FactoryRecipeRecord recipe in RecipesOf(building.Id))
                {
                    if ((recipe.Modes.Count == 0 || recipe.Modes.Contains(mode.Id))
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
