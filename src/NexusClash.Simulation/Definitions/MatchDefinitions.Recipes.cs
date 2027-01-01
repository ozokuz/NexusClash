using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace NexusClash.Simulation.Definitions;

/// <summary>The factory recipes, by building and by id.</summary>
public sealed partial class MatchDefinitions
{
    private readonly Dictionary<DefinitionId, FactoryRecipeRecord> _recipesById;
    private readonly Dictionary<DefinitionId, ValueList<FactoryRecipeRecord>> _recipesByFactory;

    /// <summary>
    /// The recipes building <paramref name="factory"/> can run, in their authored order; empty for one that runs none.
    /// The match, its Bots, its Guests and the HUD all ask here, of the definitions narrowed for that match
    /// (<see cref="ReachableBy"/>), so whatever gives a building other recipes in some match changes those definitions.
    /// </summary>
    public ValueList<FactoryRecipeRecord> RecipesOf(DefinitionId factory) =>
        _recipesByFactory.TryGetValue(factory, out ValueList<FactoryRecipeRecord>? recipes) ? recipes : [];

    public bool TryGetRecipe(DefinitionId id, [NotNullWhen(true)] out FactoryRecipeRecord? recipe) => _recipesById.TryGetValue(id, out recipe);

    /// <summary>
    /// The recipe a new <paramref name="factory"/> starts with, of those that <paramref name="canRun"/> where it stands: the one
    /// for a Deposit, or else the first whose Raw resources are all gathered at full speed in <paramref name="environment"/>, or
    /// else the first. Null when it can run none.
    /// </summary>
    public FactoryRecipeRecord? FirstRecipeOf(DefinitionId factory, EnvironmentRecord environment, Func<FactoryRecipeRecord, bool> canRun)
    {
        ArgumentNullException.ThrowIfNull(environment);
        FactoryRecipeRecord[] runnable = [.. RecipesOf(factory).Where(canRun)];
        return runnable.FirstOrDefault(recipe => recipe.OnDeposit != null)
            ?? runnable.FirstOrDefault(recipe => IsSuppliedAtFullSpeed(recipe, environment))
            ?? runnable.FirstOrDefault();
    }

    private bool IsSuppliedAtFullSpeed(FactoryRecipeRecord recipe, EnvironmentRecord environment)
    {
        foreach (GoodAmount input in recipe.Inputs)
        {
            if (GetGood(input.Good).DepositYield > 0 && !environment.GathersAtFullSpeed(input.Good))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True when <paramref name="building"/> may stand on a Deposit of <paramref name="deposit"/>: one of its recipes is for that.</summary>
    public bool StandsOn(DefinitionId building, DefinitionId deposit)
    {
        if (GetBuilding(building).KnowHow?.Pit != null)
        {
            return false; // Only on what is left of one.
        }

        foreach (FactoryRecipeRecord recipe in RecipesOf(building))
        {
            if (recipe.OnDeposit == deposit)
            {
                return true;
            }
        }

        return false;
    }

    private static Dictionary<DefinitionId, ValueList<FactoryRecipeRecord>> GroupByFactory(ValueList<FactoryRecipeRecord> recipes)
    {
        Dictionary<DefinitionId, ValueList<FactoryRecipeRecord>> byFactory = [];
        foreach (FactoryRecipeRecord recipe in recipes)
        {
            byFactory[recipe.Factory] = byFactory.TryGetValue(recipe.Factory, out ValueList<FactoryRecipeRecord>? others) ? [.. others, recipe] : [recipe];
        }

        return byFactory;
    }

    /// <summary>These definitions, of the whole catalogue, with the recipes of <paramref name="world"/> in place of those of the same id.</summary>
    internal MatchDefinitions WithRecipesOf(EnvironmentRecord? world)
    {
        if (world == null || world.Recipes.Count == 0)
        {
            return this;
        }

        foreach (FactoryRecipeRecord own in world.Recipes)
        {
            if (!_buildingsById.ContainsKey(own.Factory) || (_recipesById.TryGetValue(own.Id, out FactoryRecipeRecord? usual) && usual.Factory != own.Factory))
            {
                throw new ArgumentException($"Environment \"{world.Id}\" changes recipe \"{own.Id}\" of \"{own.Factory}\", which doesn't exist.");
            }
        }

        return new MatchDefinitions(
            Rules, BotTuning, Goods, Units, Buildings,
            [.. Recipes.Select(recipe => world.Recipes.FirstOrDefault(own => own.Id == recipe.Id) ?? recipe), .. world.Recipes.Where(own => !_recipesById.ContainsKey(own.Id) && (own.Modes.Count == 0 || own.Modes.Any(mode => Modes.Any(each => each.Id == mode))))], Factions, Modes, Environments);
    }

    /// <summary>These definitions with the prices <paramref name="world"/> has for Goods nobody trades elsewhere, each with a Shelf as full as a dear Good's.</summary>
    internal MatchDefinitions WithPricesOf(EnvironmentRecord? world)
    {
        const int usualShelf = 40;
        return world == null || world.Prices.Count == 0 ? this : new MatchDefinitions(
            Rules, BotTuning, [.. Goods.Select(good => world.Prices[good.Id] is > 0 and int price ? good with { Price = price, NormalShelf = good.NormalShelf > 0 ? good.NormalShelf : usualShelf } : good)], Units, Buildings, Recipes, Factions, Modes, Environments);
    }

    private void ValidateRecipes()
    {
        foreach (FactoryRecipeRecord recipe in Recipes)
        {
            string owner = $"recipe \"{recipe.Id}\"";
            RequireBuilding(recipe.Factory, owner);
            RequireGoods(recipe.Outputs, owner);
            RequireGoods(recipe.Inputs, owner);
            if (recipe.OnDeposit is DefinitionId deposit)
            {
                RequireGood(deposit, owner);
            }

            if (recipe.Fuel is DefinitionId fuel && recipe.Inputs[fuel] <= 0)
            {
                throw new ArgumentException($"{owner} burns \"{fuel}\", which it doesn't take.");
            }

            if (recipe is not { BlastRadius: >= 0f, BlastDamage: >= 0 })
            {
                throw new ArgumentException($"{owner} blows up less than not at all.");
            }

            foreach (DefinitionId mode in recipe.Modes)
            {
                if (!_modesById.ContainsKey(mode))
                {
                    throw new ArgumentException($"{owner} is for a Match mode \"{mode}\", which doesn't exist.");
                }
            }

            if (recipe.Outputs.IsEmpty && (recipe.Inputs.IsEmpty || (!IsGenerator(recipe.Factory) && GetBuilding(recipe.Factory).Ruin is not Glades.Ruins.LightWay)))
            {
                throw new ArgumentException($"{owner} makes nothing.");
            }
        }
    }
}
