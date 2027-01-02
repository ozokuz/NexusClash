using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Finds the shortest chain of buildings that brings in a Good on the Map the Bot plays: its Station where a Deposit lies, or a factory whose inputs can be had the same way. So a
/// Bot needs no plan for each world. Good for one decision.
/// </summary>
internal sealed class SupplyChains(BotWorld w)
{
    private readonly Dictionary<DefinitionId, bool> _liesOnMap = [];

    /// <summary>
    /// What is left to build before the Side gets more of <paramref name="good"/>, what has to stand first before the rest; empty when all of it stands or is being built. Null when
    /// it can't be had here. Adds every Good of the chain to <paramref name="goods"/>, and what its buildings still cost with the amount.
    /// </summary>
    public List<DefinitionId>? StepsTo(DefinitionId good, Dictionary<DefinitionId, int> goods) => Find(good, [], goods);

    private List<DefinitionId>? Find(DefinitionId good, List<DefinitionId> path, Dictionary<DefinitionId, int> goods)
    {
        if (path.Contains(good))
        {
            return null;
        }

        (List<DefinitionId> Steps, Dictionary<DefinitionId, int> Goods)? best = null;
        List<DefinitionId> further = [.. path, good];
        foreach (DefinitionId id in w.Match.FactionOf(w.Side).Buildings)
        {
            BuildingRecord building = w.Match.Definitions.GetBuilding(id);
            bool stands = w.Buildings.Any(each => each.IsAlive && !each.IsDeconstructing && each.Definition == id);
            if (!stands && !w.MayPlace(id))
            {
                continue;
            }

            if (building.StationGood == good && IsServed(good) is bool served && (served || LiesOnMap(good)))
            {
                Consider(building, [], served);
            }

            foreach (FactoryRecipeRecord recipe in w.Match.Definitions.RecipesOf(id))
            {
                if (recipe.Outputs[good] > 0 && !recipe.NeedsPower && (recipe.OnDeposit == null || HasDepositFor(recipe, stands)) && w.Match.MayMake(w.Side, recipe.Id).IsAllowed)
                {
                    Consider(building, recipe.Inputs, stands);
                }
            }
        }

        if (best is not { } found)
        {
            return null;
        }

        goods.TryAdd(good, 0);
        foreach ((DefinitionId each, int amount) in found.Goods)
        {
            goods[each] = SimMath.Max(goods.GetValueOrDefault(each), amount);
        }

        return found.Steps;

        void Consider(BuildingRecord building, GoodAmounts inputs, bool stands)
        {
            List<DefinitionId> steps = [];
            Dictionary<DefinitionId, int> needed = [];
            foreach (GoodAmount cost in stands ? [] : building.Cost)
            {
                if (w.Stockpile[cost.Good] < cost.Amount)
                {
                    if (!Add(cost.Good))
                    {
                        return;
                    }

                    needed[cost.Good] = SimMath.Max(needed.GetValueOrDefault(cost.Good), cost.Amount);
                }
            }

            foreach (GoodAmount input in inputs)
            {
                if (!Add(input.Good))
                {
                    return;
                }
            }

            if (!stands)
            {
                steps.Add(building.Id);
            }

            if (best == null || steps.Count < best.Value.Steps.Count)
            {
                best = (steps, needed);
            }

            bool Add(DefinitionId needs)
            {
                if (Find(needs, further, needed) is not { } first)
                {
                    return false;
                }

                steps.AddRange(first.Where(step => !steps.Contains(step)));
                return true;
            }
        }
    }

    /// <summary>True while a Station of the Side gathers it. The Bot also counts a Good as served that lies nowhere on the Map, to go on with its opening; that is no way to get any.</summary>
    private bool IsServed(DefinitionId good) =>
        w.Buildings.Any(building => building.IsAlive && w.StationGoodOf(building) == good) && w.HasActiveOrBuildingStationServingDeposits(good);

    /// <summary>True for a recipe of a factory that stands on a Deposit and nowhere else, while it has one or there is one for it. Any other factory has an easier way for its chain.</summary>
    private bool HasDepositFor(FactoryRecipeRecord recipe, bool stands) =>
        w.Match.Definitions.RecipesOf(recipe.Factory).All(each => each.OnDeposit != null) && (stands || w.DepositsToBuildOn(recipe.OnDeposit!.Value).Count > 0);

    private bool LiesOnMap(DefinitionId good)
    {
        if (!_liesOnMap.TryGetValue(good, out bool lies))
        {
            _liesOnMap[good] = lies = w.GathersInFill(good) || w.NearestAvailableDeposits(good, 1).Count > 0;
        }

        return lies;
    }
}
