using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Which of its recipes an automatic factory runs. A new one starts with one that suits where it stands and the Environment; an order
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
        if (building.AutomaticFactory is AutomaticFactoryState cycle
            && Definitions.FirstRecipeOf(building.Definition, Environment, recipe => CanRunAt(building, recipe) && MayMake(building.Side, recipe.Id, place: building.Position).IsAllowed) is FactoryRecipeRecord first)
        {
            cycle.SwitchTo(first.Id, 0f);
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

        if (MayMake(building.Side, named, place: building.Position) is { IsAllowed: false } locked)
        {
            return OrderRejections.Of(locked);
        }

        bool usedNone = PowerUseOf(building).Amount == 0;
        if (IsGenerator(building))
        {
            // The fire burns on, and takes the other fuel next.
            cycle.GoOnWith(named);
            ForgetPowerUse(building, usedNone);
            SizeTrays(building);
            return OrderRejection.None;
        }

        cycle.SwitchTo(named, Mode.RecipeSwitchSeconds * CostPerMilleOf(building.Side, LoweredCost.RecipeSwitch, building) / 1000f);
        ForgetPowerUse(building, usedNone);
        SizeTrays(building);
        return OrderRejection.None;
    }

    /// <summary>True when <paramref name="building"/> meets the conditions of <paramref name="recipe"/> where it stands.</summary>
    private bool CanRunAt(BuildingState building, FactoryRecipeRecord recipe) => CanRunAt(building.Definition, building.Position, building.Footprint, recipe);

    private bool CanRunAt(DefinitionId building, System.Numerics.Vector3 position, System.Numerics.Vector2 footprint, FactoryRecipeRecord recipe, System.Func<EntityId, bool>? counts = null) =>
        recipe.OnDeposit is not DefinitionId good
        || DepositsTouching(position, footprint.X * 0.5f, footprint.Y * 0.5f).Any(deposit => DepositSites.Offers(Definitions.GetBuilding(building), deposit.IsDepleted, deposit.Youth) && deposit.Good == good && counts?.Invoke(deposit.Id) != false
            && DepositSites.Covers(position, footprint * 0.5f, deposit.Position, Settings.DepositFootprint));
}
