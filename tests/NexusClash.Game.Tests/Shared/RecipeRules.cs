using NexusClash.Entities.Buildings;
using NexusClash.Tools;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Tests.Shared;

/// <summary>Match rules in which the Metal Factory has a second recipe that runs anywhere, 1 Wood → 3 Metal and 2 Crystal.</summary>
internal static class RecipeRules
{
    public static readonly DefinitionId Second = new("test_second");

    public static MatchRulesResource Create()
    {
        var rules = (MatchRulesResource)MatchConfig.LoadDefaultRules().Duplicate();
        rules.AutomaticRecipes =
        [
            .. rules.AutomaticRecipes,
            new FactoryRecipeDefinition
            {
                Id = Second.Value, Factory = BuildingIds.MetalFactory.Value, Inputs = new() { ["wood"] = 1 },
                OutputGood = "metal", OutputAmount = 3, ByProducts = new() { ["crystal"] = 2 }, CycleSeconds = 5f,
            },
        ];
        return rules;
    }
}
