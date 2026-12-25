using System;
using NexusClash.Entities.Buildings;
using NexusClash.Tools;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Tests.Shared;

/// <summary>
/// A Metal Factory with a second recipe, 1 Wood → 3 Metal and 2 Crystal, in the default match rules for as long as
/// the returned token lives. No shipped building has two.
/// </summary>
internal static class RecipeRules
{
    public static readonly DefinitionId Second = new("test_second");

    public static IDisposable Install()
    {
        MatchRulesResource rules = MatchConfig.LoadDefaultRules();
        var restore = new Restore(rules, rules.AutomaticRecipes);
        rules.AutomaticRecipes =
        [
            .. rules.AutomaticRecipes,
            new FactoryRecipeDefinition
            {
                Id = Second.Value, Factory = BuildingIds.MetalFactory.Value, Inputs = new() { ["wood"] = 1 },
                OutputGood = "metal", OutputAmount = 3, ByProducts = new() { ["crystal"] = 2 }, CycleSeconds = 5f,
            },
        ];
        return restore;
    }

    private sealed class Restore(MatchRulesResource rules, FactoryRecipeDefinition[] recipes) : IDisposable
    {
        public void Dispose() => rules.AutomaticRecipes = recipes;
    }
}
