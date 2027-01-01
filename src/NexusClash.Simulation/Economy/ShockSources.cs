using System;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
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
        return building?.IsUnderConstruction == false && GoodOf(building, definitions) is DefinitionId good && (shock.MaySlow(good) || (shock.MayBurnMore && MakesSomething(building)));
    }

    /// <summary>True when <paramref name="shock"/> slows <paramref name="building"/> unless it is Covered, now that everybody sees how strong it is.</summary>
    public static bool IsHit(ShockRecord shock, bool isHard, BuildingView building, MatchDefinitions definitions)
    {
        ArgumentNullException.ThrowIfNull(shock);
        return building?.IsUnderConstruction == false && GoodOf(building, definitions) is DefinitionId good
            && shock.CardsOf(isHard).Any(each => each.Card.EffectOf<SlowSources>()?.Goods.Contains(good) == true || (each.Card.EffectOf<BurnMore>() != null && MakesSomething(building)));
    }

    /// <summary><paramref name="recipe"/> as <paramref name="building"/> runs it now: with what a shock has it burn on top, unless the building is covered.</summary>
    public static FactoryRecipeRecord InShock(MatchView view, MatchDefinitions definitions, MatchModeRecord mode, EntityId building, FactoryRecipeRecord recipe)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(recipe);
        if (view.Shocks?.Current is not ShockView current || mode?.Economy is not EconomyRecord economy || BuildingEffects.IsCovered(view, economy, building))
        {
            return recipe;
        }

        foreach (ShockCardRecord each in definitions.Environments.SelectMany(world => world.Shocks).Where(shock => shock.Id == current.Shock).SelectMany(shock => shock.CardsOf(current.IsHard)))
        {
            recipe = each.Card.EffectOf<BurnMore>() is BurnMore more ? recipe with { Inputs = more.AddTo(recipe.Inputs, recipe.Outputs) } : recipe;
        }

        return recipe;
    }

    private static bool MakesSomething(BuildingView building) => building.Detail?.AutomaticFactory != null;
}
