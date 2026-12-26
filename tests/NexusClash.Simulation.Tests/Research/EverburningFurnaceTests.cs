using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Research;

/// <summary>The furnace that may never go cold (<see cref="FurnaceRecord"/>).</summary>
public sealed class EverburningFurnaceTests
{
    private static readonly DefinitionId _furnace = new("everburning_furnace");
    private static readonly DefinitionId _coal = new("coal");

    /// <summary>A Faction that smelts in a building of its own gets it all the same: it is no other Smelter.</summary>
    [Fact]
    public void AFactionWithItsOwnSmelterMayBuildIt()
    {
        Match match = TestColonies.Begin(ShippedElarans.Id);
        Assert.False(match.FactionOf(SideId.Cyan).CanPlace(new DefinitionId("metal_factory")));
        Assert.True(match.FactionOf(SideId.Cyan).CanPlace(new DefinitionId("everburning_furnace")));
    }

    /// <summary>One batch makes all three. Without Ore the fire waits as long as there is fuel; without fuel it cracks, unless some comes in time.</summary>
    [Fact]
    public void WithoutFuelItCracksAndIsLost()
    {
        Match match = TestColonies.Begin();
        EntityId furnace = match.AddBuilding(SideId.Cyan, _furnace, new Vector3(0f, 0f, 12f));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.SwitchRecipe(SideId.Cyan, furnace, new("everburning_furnace_coal")));
        EntityId[] crew = TestColonies.Crew(match, furnace);
        int patience = match.Definitions.GetBuilding(_furnace).KnowHow!.Furnace!.CracksAfterSeconds;
        TestResearch.Run(match, patience + 5);
        Assert.True(match.TryGetBuilding(furnace, out _)); // Nobody has lit it yet.

        Stock(match, furnace, batches: 1, coal: 2);
        Assert.True(TestMatches.RunUntil(match, () => TestColonies.In(match, furnace, StoreRole.OutTray)[new DefinitionId("steel")] > 0, 60f));
        GoodAmounts made = TestColonies.In(match, furnace, StoreRole.OutTray);
        Assert.All(new[] { "metal", "glass", "steel" }, good => Assert.True(made[new DefinitionId(good)] > 0));
        TestResearch.Run(match, patience + 5);
        Assert.Null(Shown(match, furnace).KnowHow);

        Stock(match, furnace, batches: 1, coal: 0);
        Assert.True(TestMatches.RunUntil(match, () => Shown(match, furnace).KnowHow?.SecondsToFallIn < patience / 2, 120f));
        ReasonStep why = match.WhyStopped(match.GetBuilding(furnace))!.Steps[0];
        Assert.Equal((ReasonKind.FallsIn, _coal), (why.Kind, why.Good));
        Stock(match, furnace, batches: 1, coal: 1);
        TestMatches.RunTicks(match, 1);
        Assert.Null(Shown(match, furnace).KnowHow);

        List<TickEvent> events = [];
        Assert.True(TestMatches.RunUntil(match, () => !match.TryGetBuilding(furnace, out _), 180f, events));
        Assert.True(Assert.Single(events.OfType<PitFellIn>()).WentCold);
        Assert.All(crew, worker => Assert.True(match.GetUnit(worker).IsAlive));
        Assert.Null(match.FindGoodsError());
    }

    private static void Stock(Match match, EntityId furnace, int batches, int coal)
    {
        GoodAmounts inputs = match.Definitions.RecipesOf(_furnace).Single(recipe => recipe.Fuel == _coal).Inputs;
        match.StageGoods(furnace, StoreRole.InTray, [.. inputs.Where(input => input.Good != _coal).Select(input => input with { Amount = input.Amount * batches }), .. coal > 0 ? [new GoodAmount(_coal, coal)] : System.Array.Empty<GoodAmount>()]);
    }

    private static BuildingView Shown(Match match, EntityId id) => Observer.Observe(match, Viewer.Of(SideId.Cyan)).Buildings.Single(each => each.Id == id);
}
