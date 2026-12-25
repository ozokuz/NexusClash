using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;
using static NexusClash.Simulation.Tests.Shared.TestNeighbourhood;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>What buildings that share an edge do for each other, and to each other, in a Match mode with such rules.</summary>
public sealed class GoodNeighbourTests
{
    [Fact]
    public void EveryFifthBatchNeedsNothingOfWhatANeighbourMakes()
    {
        Match match = OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestMatches.Station, West);
        match.AddBuilding(SideId.Cyan, Kitchen, Middle);

        RunBatches(match, 10);

        // Two of ten took no Wood. Nobody beside it makes Ore.
        Assert.Equal((8, 10), Used(match));
    }

    [Fact]
    public void OnlyFinishedBuildingsOfTheSameSideThatShareAnEdgeCount()
    {
        Match match = OnFlatGround();
        match.AddBuilding(SideId.Cyan, TestMatches.Station, West + North - Middle);
        match.AddBuilding(SideId.Orange, TestMatches.Station, West);
        match.AddBuilding(SideId.Cyan, TestMatches.Station, East, underConstruction: true);
        match.AddBuilding(SideId.Cyan, Kitchen, Middle);

        RunBatches(match, 5);

        Assert.Equal((5, 5), Used(match));
    }

    [Fact]
    public void ABuildingHasTwoGoodNeighboursAtMostOneForEachGood()
    {
        FactoryRecipeRecord three = new()
        {
            Id = new("test_feast"),
            Factory = Kitchen,
            Inputs = ShippedGoods.Of(wood: 1, ore: 1, metal: 1),
            Outputs = ShippedGoods.Of(crystal: 1),
            CycleSeconds = 1f,
        };
        MatchDefinitions definitions = NeighbourDefinitions();
        Match match = OnFlatGround(definitions: definitions.With(recipes: [definitions.Recipes[0], definitions.Recipes[1], three]));
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 50, ore: 50, metal: 50));
        match.AddBuilding(SideId.Cyan, TestMatches.Station, West);
        match.AddBuilding(SideId.Cyan, TestMatches.Station, North);
        match.AddBuilding(SideId.Cyan, TestMatches.OreStation, East);
        EntityId third = match.AddBuilding(SideId.Cyan, TestMatches.MetalFactory, South);
        TestOrders.OnBuilding(match, MatchOrderKind.PauseAutomaticFactory, third, 1);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 50, ore: 50, metal: 50));
        match.AddBuilding(SideId.Cyan, Kitchen, Middle);

        // The Metal Factory's smoke makes a batch a third longer.
        TestMatches.RunTicks(match, (4 * CycleTicks * 4 / 3) + 10);

        GoodAmounts left = TestMatches.GoodsOf(match, SideId.Cyan);
        Assert.Equal((46, 46, 45), (left[ShippedGoods.Wood], left[ShippedGoods.Ore], left[ShippedGoods.Metal]));
    }

    [Fact]
    public void ASmokingNeighbourSlowsABuildingThatMindsItWhoeverOwnsIt()
    {
        Match clean = OnFlatGround();
        clean.AddBuilding(SideId.Cyan, Kitchen, Middle);
        clean.AddBuilding(SideId.Orange, TestMatches.MetalFactory, West + new System.Numerics.Vector3(-1f, 0f, 0f));
        Match smoky = OnFlatGround();
        smoky.AddBuilding(SideId.Cyan, Kitchen, Middle);
        EntityId rival = smoky.AddBuilding(SideId.Orange, TestMatches.MetalFactory, West);
        EntityId second = smoky.AddBuilding(SideId.Orange, TestMatches.MetalFactory, East);
        int ticks = (12 * CycleTicks) + (CycleTicks / 2);

        // One free cell between them is enough, and a second chimney does no more harm.
        Assert.Equal(12, CrystalMadeIn(clean, SideId.Cyan, ticks));
        Assert.Equal(9, CrystalMadeIn(smoky, SideId.Cyan, ticks));

        TestOrders.OnBuilding(smoky, MatchOrderKind.Demolish, SideId.Orange, rival);
        TestOrders.OnBuilding(smoky, MatchOrderKind.Demolish, SideId.Orange, second);
        Assert.Equal(12, CrystalMadeIn(smoky, SideId.Cyan, ticks));
    }

    private static void RunBatches(Match match, int batches)
    {
        // The last one starts a few ticks before the end.
        TestMatches.RunTicks(match, ((batches - 1) * CycleTicks) + (CycleTicks / 2));
    }

    private static (int Wood, int Ore) Used(Match match)
    {
        GoodAmounts left = TestMatches.GoodsOf(match, SideId.Cyan);
        return (50 - left[ShippedGoods.Wood], 50 - left[ShippedGoods.Ore]);
    }
}
