using System;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Definitions;

/// <summary>A Match mode has recipes of its own: a match holds those of its mode, and offers no building that has none there.</summary>
public sealed class ModeRecipeTests
{
    private static readonly DefinitionId _market = new("test_market");

    private static MatchDefinitions Definitions()
    {
        MatchDefinitions from = TestRecipes.Definitions();
        return from.With(
            modes: [TestMatches.ShortCombat, TestMatches.ShortCombat with { Id = _market }],
            recipes:
            [
                .. from.Recipes.Select(recipe =>
                    recipe.Id == TestRecipes.Plain ? recipe with { Modes = [TestMatches.ShortCombat.Id] }
                    : recipe.Id == TestRecipes.Rich ? recipe with { Modes = [_market] }
                    : recipe.Factory == TestMatches.MunitionsFactory ? recipe with { Modes = [_market] }
                    : recipe),
            ]);
    }

    private static MatchDefinitions Played(DefinitionId? mode) => Definitions().ReachableBy([], [ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal], mode);

    private static DefinitionId[] WorksRecipes(DefinitionId? mode) => [.. Played(mode).RecipesOf(TestRecipes.Works).Select(recipe => recipe.Id)];

    [Fact]
    public void AMatchHoldsTheRecipesOfItsModeAndThoseOfEveryMode()
    {
        Assert.Equal([TestRecipes.Plain, TestRecipes.OnCrystal], WorksRecipes(null));
        Assert.Equal([TestRecipes.Rich, TestRecipes.OnCrystal], WorksRecipes(_market));
        Assert.Throws<ArgumentException>(() => WorksRecipes(new DefinitionId("nothing")));
    }

    [Fact]
    public void AFactoryWithoutARecipeInTheModeIsNotOffered()
    {
        Assert.DoesNotContain(TestMatches.MunitionsFactory, Played(null).Factions[0].Buildings);
        Assert.Contains(TestMatches.MunitionsFactory, Played(_market).Factions[0].Buildings);
    }
}
