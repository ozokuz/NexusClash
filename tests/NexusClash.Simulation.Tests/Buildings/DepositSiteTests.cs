using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Buildings;

/// <summary>
/// A building with a recipe for a Deposit may stand on one, which it then covers whole: the test Works on Crystal
/// (<see cref="TestRecipes"/>). Every other building, and every other Deposit, blocks as before.
/// </summary>
public sealed class DepositSiteTests
{
    private static readonly Vector3 _spot = TestRecipes.WorksSpot;
    private static readonly MatchDefinitions _definitions = Definitions();

    [Fact]
    public void ABuildingIsBuiltOnTheDepositItsRecipeIsForAndRunsThatRecipe()
    {
        Match match = OnDeposit(ShippedGoods.Crystal);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, _spot + new Vector3(0f, 0f, -4f));

        AssertAgrees(match, TestRecipes.Works, _spot, PlacementRejection.None);
        Assert.True(TestMatches.Place(match, SideId.Cyan, TestRecipes.Works, _spot).Succeeded);

        EntityId works = match.Buildings.Single().Id;
        Assert.True(TestOrders.For(match, MatchOrderKind.Build, [worker], works).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(works).IsOperational, 60f));
        Assert.True(TestRecipes.Switch(match, works, TestRecipes.OnCrystal).Succeeded);
    }

    [Fact]
    public void TheDepositHasToLieWhollyUnderTheBuilding()
    {
        Match match = OnDeposit(ShippedGoods.Crystal);

        AssertAgrees(match, TestRecipes.Works, _spot + new Vector3(1f, 0f, 1f), PlacementRejection.None);
        AssertAgrees(match, TestRecipes.Works, _spot + new Vector3(2f, 0f, 0f), PlacementRejection.DepositNotCovered);
    }

    [Fact]
    public void ADepositOfAnotherGoodAndABuildingWithoutARecipeForItStayBlocked()
    {
        AssertAgrees(OnDeposit(ShippedGoods.Wood), TestRecipes.Works, _spot, PlacementRejection.BlockedByDeposit);
        AssertAgrees(OnDeposit(ShippedGoods.Crystal), TestMatches.MetalFactory, _spot, PlacementRejection.BlockedByDeposit);
    }

    [Fact]
    public void TheForecastNamesTheRecipeTheBuildingWouldStartWith()
    {
        // Listed first, as the shipped recipes for a vent are, so a building that can run it does.
        MatchDefinitions ventFirst = _definitions.With(recipes: [.. _definitions.Recipes.OrderByDescending(recipe => recipe.OnDeposit != null)]);
        Match match = OnDeposit(ShippedGoods.Crystal, ventFirst);
        Vector3 beside = -_spot;

        Assert.Equal(TestRecipes.OnCrystal, Forecast(match, _spot));
        Assert.Equal(TestRecipes.Plain, Forecast(match, beside));
        Assert.Equal(TestRecipes.OnCrystal, RunBy(match, match.AddBuilding(SideId.Cyan, TestRecipes.Works, _spot)));
        Assert.Equal(TestRecipes.Plain, RunBy(match, match.AddBuilding(SideId.Cyan, TestRecipes.Works, beside)));
    }

    /// <summary>The Works 4 cells wide and deep, so that a Deposit of 2 by 2 cells has some play under it.</summary>
    private static MatchDefinitions Definitions()
    {
        MatchDefinitions from = TestRecipes.Definitions();
        return from.With(buildings: [.. from.Buildings.Select(building => building.Id == TestRecipes.Works ? building with { WidthCells = 4, DepthCells = 4 } : building)]);
    }

    private static Match OnDeposit(DefinitionId good, MatchDefinitions? definitions = null)
    {
        Match match = TestMatches.OnFlatGround(definitions: definitions ?? _definitions);
        match.AddDeposit(good, _spot, 100);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(500, 500, 500, 500, 500));
        TestMatches.RunTicks(match, 1);
        return match;
    }

    private static MatchView ViewOf(Match match) => Observer.Observe(match, Viewer.Of(SideId.Cyan));

    private static DefinitionId? Forecast(Match match, Vector3 at)
    {
        PlacementCheck check = match.CheckPlacement(SideId.Cyan, TestRecipes.Works, at);
        return DepositSites.RecipeAt(ViewOf(match), match.Definitions, match.Settings, TestRecipes.Works, check.Position, check.Placement)?.Id;
    }

    private static DefinitionId? RunBy(Match match, EntityId building) => match.GetBuilding(building).AutomaticFactory!.Recipe;

    private static void AssertAgrees(Match match, DefinitionId building, Vector3 at, PlacementRejection expected)
    {
        Assert.Equal(expected, match.CheckPlacement(SideId.Cyan, building, at).Rejection);
        Assert.Equal(expected, PlacementPreview.Check(ViewOf(match), match.Definitions, match.Settings, SideId.Cyan, building, at).Rejection);
    }
}
