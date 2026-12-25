using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Which of its recipes an automatic factory runs. A new one runs the first it can where it stands; an order
/// switches it to another, which takes the time the Match mode sets.
/// </summary>
public sealed partial class Match
{
    /// <summary>The recipe <paramref name="building"/> runs or is getting ready for; null when it runs none.</summary>
    internal FactoryRecipeRecord? ActiveRecipeOf(BuildingState building) =>
        building.AutomaticFactory?.Recipe is DefinitionId id && Definitions.TryGetRecipe(id, out FactoryRecipeRecord? recipe) ? recipe : null;

    /// <summary>Gives a new factory its first recipe, ready to run.</summary>
    private void ChooseFirstRecipe(BuildingState building)
    {
        if (building.AutomaticFactory is not AutomaticFactoryState cycle)
        {
            return;
        }

        foreach (FactoryRecipeRecord recipe in Definitions.RecipesOf(building.Definition))
        {
            if (CanRunAt(building, recipe))
            {
                cycle.SwitchTo(recipe.Id, 0f);
                return;
            }
        }
    }

    private OrderRejection SwitchRecipe(BuildingState building, AutomaticFactoryState cycle, DefinitionId? id)
    {
        if (id is not DefinitionId named || !Definitions.TryGetRecipe(named, out FactoryRecipeRecord? recipe) || recipe.Factory != building.Definition)
        {
            return OrderRejection.RecipeNotRunHere;
        }

        if (cycle.Recipe == named)
        {
            return OrderRejection.AlreadySet;
        }

        if (!CanRunAt(building, recipe))
        {
            return OrderRejection.RecipeNeedsDeposit;
        }

        cycle.SwitchTo(named, Mode.RecipeSwitchSeconds * CostFactorOf(building.Side, LoweredCost.RecipeSwitch, building));
        return OrderRejection.None;
    }

    /// <summary>True when <paramref name="building"/> meets the conditions of <paramref name="recipe"/> where it stands.</summary>
    private bool CanRunAt(BuildingState building, FactoryRecipeRecord recipe) =>
        recipe.OnDeposit is not DefinitionId good
        || _deposits.Exists(deposit => !deposit.IsDepleted && deposit.Good == good
            && DepositSites.Covers(building.Position, building.Footprint * 0.5f, deposit.Position, Settings.DepositFootprint));
}
