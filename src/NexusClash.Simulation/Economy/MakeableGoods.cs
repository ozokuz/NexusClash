using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Economy;

/// <summary>Which Goods a Faction can make on a Map out of nothing it has to buy, worked out from the definitions alone.</summary>
internal static class MakeableGoods
{
    /// <summary>
    /// What <paramref name="faction"/> can gather from the <paramref name="deposits"/> of the Map with the Stations and Units it can have, and
    /// everything its factories make of that, step by step.
    /// </summary>
    public static HashSet<DefinitionId> Of(MatchDefinitions definitions, FactionRecord faction, IReadOnlySet<DefinitionId> deposits)
    {
        BuildingRecord[] buildings = [.. faction.Buildings.Append(faction.Hq).Distinct().Select(definitions.GetBuilding)];
        HashSet<DefinitionId> gatherable =
        [
            .. faction.OpeningUnits.Select(opening => opening.Unit)
                .Concat(buildings.SelectMany(building => building.Produces))
                .Concat(buildings.Where(building => building.Arrivals != null).Select(building => building.Arrivals!.Unit))
                .SelectMany(unit => definitions.GetUnit(unit).Gathering?.Goods ?? []),
        ];
        HashSet<DefinitionId> made = [.. buildings
            .Where(building => building.StationGood is DefinitionId good && gatherable.Contains(good)
                && (building.GathersAroundDeposits ? deposits.Count > 0 : deposits.Contains(good)))
            .Select(building => building.StationGood!.Value)];
        FactoryRecipeRecord[] recipes = [.. buildings.SelectMany(building => definitions.RecipesOf(building.Id))
            .Where(recipe => recipe.OnDeposit is not DefinitionId deposit || deposits.Contains(deposit))];
        int before;
        do
        {
            before = made.Count;
            foreach (FactoryRecipeRecord recipe in recipes)
            {
                if (recipe.Inputs.All(input => input.Amount <= 0 || made.Contains(input.Good)))
                {
                    made.UnionWith(recipe.Outputs.Where(output => output.Amount > 0).Select(output => output.Good));
                }
            }
        }
        while (made.Count > before);

        return made;
    }
}
