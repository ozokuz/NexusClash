using System;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Economy;

/// <summary>Which buildings a shock can slow, worked out from what a viewer sees alone. The rule itself is Match.WorldFactorOf.</summary>
public static class ShockSources
{
    /// <summary>The Good <paramref name="building"/> gathers or makes; null for one that does neither, and for a rival's that could be making several.</summary>
    public static DefinitionId? GoodOf(BuildingView building, MatchDefinitions definitions)
    {
        ArgumentNullException.ThrowIfNull(building);
        ArgumentNullException.ThrowIfNull(definitions);
        if (definitions.GetBuilding(building.Definition).StationGood is DefinitionId gathered)
        {
            return gathered;
        }

        if (building.Detail?.AutomaticFactory?.Recipe is DefinitionId active && definitions.TryGetRecipe(active, out FactoryRecipeRecord? recipe))
        {
            return recipe.MainGood;
        }

        DefinitionId[] possible = [.. definitions.RecipesOf(building.Definition).Select(each => each.MainGood).Distinct()];
        return possible.Length == 1 ? possible[0] : null;
    }

    /// <summary>True when <paramref name="shock"/> slows <paramref name="building"/> unless it is Covered, mild or hard. Which of the two is not said, as with <see cref="ShockRecord.MaySlow"/>.</summary>
    public static bool MayHit(ShockRecord shock, BuildingView building, MatchDefinitions definitions)
    {
        ArgumentNullException.ThrowIfNull(shock);
        return building?.IsUnderConstruction == false && GoodOf(building, definitions) is DefinitionId good && shock.MaySlow(good);
    }

    /// <summary>True when <paramref name="shock"/> slows <paramref name="building"/> unless it is Covered, now that everybody sees how strong it is.</summary>
    public static bool IsHit(ShockRecord shock, bool isHard, BuildingView building, MatchDefinitions definitions)
    {
        ArgumentNullException.ThrowIfNull(shock);
        return building?.IsUnderConstruction == false && GoodOf(building, definitions) is DefinitionId good
            && shock.CardsOf(isHard).Any(each => each.Card.EffectOf<SlowSources>()?.Goods.Contains(good) == true);
    }
}
