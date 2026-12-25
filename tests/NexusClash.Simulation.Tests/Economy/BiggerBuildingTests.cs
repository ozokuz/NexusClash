using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;
using static NexusClash.Simulation.Tests.Shared.TestNeighbourhood;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Buildings made Bigger: what it costs, how long they are closed, and what doubles.</summary>
public sealed class BiggerBuildingTests
{
    private const int ClosedTicks = BiggerSeconds * TickRate.TicksPerSecond;

    [Fact]
    public void ABuildingIsClosedForAWhileAndThenTakesInAndPutsOutDouble()
    {
        Match match = OnFlatGround();
        EntityId kitchen = match.AddBuilding(SideId.Cyan, Kitchen, Middle);
        long credits = TestLand.CreditsOf(match, SideId.Cyan).Hundredths;

        Assert.True(MakeBigger(match, kitchen).Succeeded);

        // Half of the 20 Wood and 10 Ore a Kitchen costs.
        Assert.Equal((40, 45), Left(match));
        Assert.Equal(credits - (BiggerCredits * 100), TestLand.CreditsOf(match, SideId.Cyan).Hundredths);
        Assert.Equal(0, CrystalMadeIn(match, SideId.Cyan, ClosedTicks - 2));
        Assert.Equal((40, 45), Left(match));

        Assert.Equal(4, CrystalMadeIn(match, SideId.Cyan, (2 * CycleTicks) + (CycleTicks / 2)));
        Assert.Equal((34, 39), Left(match));
    }

    /// <summary>As the shared production buildings do: a by-product doubles too, and is as good to a neighbour as the main Good.</summary>
    [Fact]
    public void EveryOutputOfARecipeDoublesAndHelpsANeighbour()
    {
        MatchDefinitions from = NeighbourDefinitions();
        Match match = OnFlatGround(definitions: from.With(recipes:
        [
            .. from.Recipes.Select(recipe => recipe.Factory == TestMatches.MetalFactory
                ? recipe with { Inputs = ShippedGoods.Of(ore: 1), Outputs = [new GoodAmount(ShippedGoods.Metal, 1), new GoodAmount(ShippedGoods.Wood, 3)], CycleSeconds = 1f }
                : recipe),
        ]));
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.MetalFactory, West);
        MakeBigger(match, factory);
        TestMatches.RunTicks(match, ClosedTicks - 2);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(ore: 50));

        TestMatches.RunTicks(match, (2 * CycleTicks) + (CycleTicks / 2));

        GoodAmounts made = TestMatches.GoodsOf(match, SideId.Cyan);
        Assert.Equal((4, 12), (made[ShippedGoods.Metal], made[ShippedGoods.Wood]));
        EntityId kitchen = match.AddBuilding(SideId.Cyan, Kitchen, Middle);
        Assert.Equal([new GoodNeighbour(factory, ShippedGoods.Wood)], match.GoodNeighboursOf(match.GetBuilding(kitchen)));
    }

    [Fact]
    public void OnlyAnOpenFactoryOrStationIsMadeBiggerOnceForWhatItsOwnerHas()
    {
        Match match = OnFlatGround();
        EntityId kitchen = match.AddBuilding(SideId.Cyan, Kitchen, Middle);
        EntityId hq = match.AddBuilding(SideId.Cyan, TestMatches.Hq, new Vector3(-10f, 0f, 0f));
        EntityId site = match.AddBuilding(SideId.Cyan, Kitchen, new Vector3(8.5f, 0f, 8.5f), underConstruction: true);

        Assert.Equal(OrderRejection.CannotBeBigger, MakeBigger(match, hq).Rejection);
        Assert.Equal(OrderRejection.NotOperational, MakeBigger(match, site).Rejection);
        Assert.Equal(OrderRejection.NotOwned, TestOrders.OnBuilding(match, MatchOrderKind.MakeBigger, SideId.Orange, kitchen).Rejection);

        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 9, ore: 50));
        Assert.Equal(OrderRejection.NotAffordable, MakeBigger(match, kitchen).Rejection);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 50, ore: 50));
        SideBooks books = match.BooksOf(SideId.Cyan)!;
        Credits before = books.Credits;
        books.Owe(before);
        Assert.Equal(OrderRejection.NotEnoughCredits, MakeBigger(match, kitchen).Rejection);
        Assert.Equal((50, 50), Left(match));

        books.Receive(before);
        Assert.True(MakeBigger(match, kitchen).Succeeded);
        Assert.Equal(OrderRejection.AlreadyBigger, MakeBigger(match, kitchen).Rejection);
    }

    [Fact]
    public void ABiggerFactorySavesItsOwnDoubledInputAndABiggerNeighbourSavesNoMore()
    {
        Match match = OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, West);
        EntityId kitchen = match.AddBuilding(SideId.Cyan, Kitchen, Middle);
        MakeBigger(match, station);
        MakeBigger(match, kitchen);
        TestMatches.RunTicks(match, ClosedTicks - 2);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 50, ore: 50));

        TestMatches.RunTicks(match, (4 * CycleTicks) + (CycleTicks / 2));

        // Five batches of 2 and 2, one of them without Wood.
        Assert.Equal((50 - 8, 50 - 10), Left(match));
    }

    [Fact]
    public void WhatItCostCountsTowardsTheWorthOfItsSide()
    {
        Match match = OnFlatGround(definitions: NeighbourDefinitions(WithWorth));
        EntityId kitchen = match.AddBuilding(SideId.Cyan, Kitchen, Middle);
        TestMatches.RunTicks(match, CycleTicks);
        Credits before = match.WorthOf(SideId.Cyan)!.Value.Buildings;

        MakeBigger(match, kitchen);
        TestMatches.RunTicks(match, CycleTicks);

        // 10 Wood at 10 and 5 Ore at 12.
        Assert.Equal(before + Credits.Of(160), match.WorthOf(SideId.Cyan)!.Value.Buildings);
    }

    [Fact]
    public void WhileItIsClosedItNeitherFeedsNorSmokes()
    {
        Match match = OnFlatGround();
        match.AddBuilding(SideId.Cyan, Kitchen, Middle);
        MakeBigger(match, match.AddBuilding(SideId.Cyan, TestMatches.Station, West));
        EntityId chimney = match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, East);
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.MakeBigger, SideId.Orange, chimney).Succeeded);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 50, ore: 50));

        Assert.Equal(3, CrystalMadeIn(match, SideId.Cyan, ClosedTicks - 5));
        Assert.Equal(0, match.GetBuilding(match.Buildings[0].Id).Works.Batches);
    }

    [Fact]
    public void WorkersOfABiggerStationBringTwiceAsMuchFromTheDepositInTheSameTime()
    {
        Match match = OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, Middle);
        EntityId deposit = match.AddDeposit(ShippedGoods.Wood, new Vector3(6f, 0f, 0f), 25);
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(4f, 0f, 0f));
        MakeBigger(match, station);
        TestMatches.RunTicks(match, ClosedTicks);
        TestMatches.SetGoods(match, SideId.Cyan, []);

        Assert.True(TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station).Succeeded);

        Assert.Equal(20, Observer.Observe(match, Viewer.Of(SideId.Cyan)).Units.Single(unit => unit.Id == worker).Detail!.CargoCapacity);

        // A Worker carries 10; the last 5 are all there is left.
        Assert.True(TestMatches.RunUntil(match, () => Left(match).Wood > 0, 20f));
        Assert.Equal(20, Left(match).Wood);
        Assert.Equal(5, match.GetDeposit(deposit).RemainingYield);
        Assert.True(TestMatches.RunUntil(match, () => Left(match).Wood > 20, 20f));
        Assert.Equal(25, Left(match).Wood);
    }

    [Fact]
    public void ItStaysBiggerForWhoeverBuysItAndTakingItDownGivesBackHalfOfThatToo()
    {
        Match match = OnFlatGround();
        EntityId sold = match.AddBuilding(SideId.Orange, Kitchen, East);
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.MakeBigger, SideId.Orange, sold).Succeeded);
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.OfferBuilding, SideId.Orange, sold, 50).Succeeded);
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.BuyBuilding, SideId.Cyan, sold, 50).Succeeded);
        Assert.Equal(0, CrystalMadeIn(match, SideId.Cyan, ClosedTicks - 3));
        Assert.Equal(2, CrystalMadeIn(match, SideId.Cyan, CycleTicks + 5));

        TestMatches.SetGoods(match, SideId.Cyan, []);
        TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, sold);
        Assert.True(TestMatches.RunUntil(match, () => match.Buildings.Count == 0, 30f));

        // Half of 20 + 10 Wood and of 10 + 5 Ore, each rounded down.
        Assert.Equal((15, 7), Left(match));
    }

    private static OrderOutcome MakeBigger(Match match, EntityId building) => TestOrders.OnBuilding(match, MatchOrderKind.MakeBigger, building);

    private static (int Wood, int Ore) Left(Match match)
    {
        GoodAmounts left = TestMatches.GoodsOf(match, SideId.Cyan);
        return (left[ShippedGoods.Wood], left[ShippedGoods.Ore]);
    }
}
