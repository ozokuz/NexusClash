using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Offers;

/// <summary>Goods for Goods over a Market Post, brought by Cart. Every step also checks that no Goods appear or vanish (<see cref="TestMatches.RunTicks"/>).</summary>
public sealed class DealTests
{
    /// <summary>More than one Cart load, more than once, with one Cart and with haulers who set out the other part.</summary>
    [Fact]
    public void BothGetWhatWasAgreedEachTime()
    {
        var trade = TestOffers.Begin(haulers: 2);
        (int wood, int ore) = (trade.Has(SideId.Cyan, TestCarts.Wood), trade.Has(SideId.Orange, TestCarts.Ore));
        (int theirWood, int ourOre) = (trade.Has(SideId.Orange, TestCarts.Wood), trade.Has(SideId.Cyan, TestCarts.Ore));
        trade.Agree(TestOffers.WoodForOre(30, 25, times: 2), hauled: true);

        trade.RunUntil(() => trade.OffersOf(SideId.Cyan).Deals.Count == 0, 400f);

        Assert.Equal((wood - 60, theirWood + 60), (trade.Has(SideId.Cyan, TestCarts.Wood), trade.Has(SideId.Orange, TestCarts.Wood)));
        Assert.Equal((ore - 50, ourOre + 50), (trade.Has(SideId.Orange, TestCarts.Ore), trade.Has(SideId.Cyan, TestCarts.Ore)));
        Assert.Equal(1, trade.OffersOf(SideId.Orange).Partners.Single().Kept);
    }

    /// <summary>A Depot nearer to the Market Post, with a door to a piece of road that leads nowhere, is no use to a Cart: it loads and unloads at the one its road leads to.</summary>
    [Fact]
    public void ACartOfADealGoesToTheDepotItsRoadLeadsTo()
    {
        var trade = TestOffers.Begin();
        Match match = trade.Match;
        EntityId cutOff = TestCarts.AddDepot(match, new Vector3(-1f, 0f, 22f), TestCarts.Wood, 50);
        TestRoads.Lay(match, RoadKind.Dirt, new Vector3(2.5f, 0f, 22.5f), new Vector3(5.5f, 0f, 22.5f));
        trade.Agree(TestOffers.WoodForOre(20, 20));

        trade.RunUntil(() => trade.OffersOf(SideId.Cyan).Deals.Count == 0 && trade.CartState.Load == null, 200f);

        Assert.Equal((0, 20), (TestCarts.HeldAt(match, cutOff, TestCarts.Ore), TestCarts.HeldAt(match, trade.Store, TestCarts.Ore)));
    }

    /// <summary>What comes from a neighbour gets its part of a full Depot and no more: with no part it would wait for ever, and with all of it a workshop there could never clear its tray.</summary>
    [Fact]
    public void WhatADealBringsHomeLeavesRoomForWhatIsMadeThere()
    {
        var trade = TestOffers.Begin();
        Match match = trade.Match;
        match.AddBuilding(SideId.Cyan, TestColonies.Sawmill, new Vector3(-10f, 0f, 22f));
        GoodsStore depot = match.Stores!.At(trade.Store)!.Depot!;
        match.StageGoods(trade.Store, StoreRole.Depot, [new GoodAmount(TestCarts.Wood, depot.FreeRoom - 10)]);
        trade.Agree(TestOffers.WoodForOre(20, 60));

        TestMatches.RunTicks(match, 150 * TickRate.TicksPerSecond);

        Assert.InRange(TestCarts.HeldAt(match, trade.Store, TestCarts.Ore), 1, 29);
        Assert.InRange(match.RoomToBring(trade.Store, TestColonies.Planks), 1, 29);
    }

    /// <summary>Carts of both Sides meet on the one road between them and in each other's yards, three each way, and none locks the others.</summary>
    [Fact]
    public void CartsOfBothSidesPassEachOther()
    {
        var trade = TestOffers.Begin();
        Match match = trade.Match;
        for (int i = 0; i < 2; i++)
        {
            match.AddCart(SideId.Cyan, trade.Store);
            TestColonies.WorkerBeside(match, trade.Store, new Vector3(i, 0f, 4f));
        }

        for (int i = 0; i < 3; i++)
        {
            match.AddCart(SideId.Orange, trade.TheirStore);
            match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), new Vector3(12f, 0f, 6f + i));
        }

        int ore = trade.Has(SideId.Cyan, TestCarts.Ore);
        trade.Agree(TestOffers.WoodForOre(80, 20));
        OrderOutcome gift = trade.Make(new OfferTerms(SideId.Cyan, [OfferItem.Of(TestCarts.Ore, 60)], [], 1, OfferRisk.Sender), by: SideId.Orange);
        Assert.True(trade.Answer(gift.Created, by: SideId.Cyan).Succeeded);

        trade.RunUntil(() => trade.OffersOf(SideId.Cyan).Deals.Count == 0, 300f);

        Assert.Equal(2, trade.OffersOf(SideId.Cyan).Partners.Single().Kept);
        Assert.Equal(ore + 80, trade.Has(SideId.Cyan, TestCarts.Ore));
    }

    /// <summary>The only road leads through a gate that its keepers have shut. It opens for the Carts of a deal with them, and until those are home nobody attacks their pullers, though a gift is done the moment it is brought.</summary>
    [Fact]
    public void TheGateOfAPartnerOpensForTheCartsOfADealUntilTheyAreHome()
    {
        var trade = TestOffers.Begin();
        Match match = trade.Match;
        EntityId gate = match.AddBuilding(SideId.Orange, TestWatches.RoadGate, new Vector3(-1.5f, 0f, 14.5f), BuildRotation.Deg90);
        EntityId guard = match.SpawnUnit(SideId.Orange, TestColonies.WorkerOf(match), new Vector3(-1.5f, 0f, 17f));
        TestOrders.Submit(match, MatchOrderKind.Crew, SideId.Orange, [guard], gate);
        Assert.True(TestMatches.RunUntil(match, () => match.GetBuilding(gate).Post.Keeper > 0, 15f));

        trade.Agree(new OfferTerms(SideId.Orange, [OfferItem.Of(TestCarts.Wood, 10)], []));
        trade.RunUntil(() => trade.OffersOf(SideId.Cyan).Deals.Count == 0, 90f);
        Assert.NotEqual(trade.Store, trade.CartState.At);
        Assert.False(match.IsHostile(match.GetUnit(trade.CartState.Puller), SideId.Orange));

        trade.RunUntil(() => trade.CartState.At == trade.Store, 60f);
        Assert.True(match.GetBuilding(gate).Post.Keeper > 0);
    }

    public enum Trouble
    {
        CalledOffByDriver,
        CalledOffByHost,
        PartGone,
        NothingToBring,
        RoadCut,
        PostBroken,
    }

    /// <summary>Whatever ends a deal in the middle of a round, both hear why, and each still has all that was its own.</summary>
    [Theory]
    [InlineData(Trouble.CalledOffByDriver, DealEnd.CalledOff, SideId.Cyan)]
    [InlineData(Trouble.CalledOffByHost, DealEnd.CalledOff, SideId.Orange)]
    [InlineData(Trouble.PartGone, DealEnd.GoodsMissing, SideId.Orange)]
    [InlineData(Trouble.NothingToBring, DealEnd.GoodsMissing, SideId.Cyan)]
    [InlineData(Trouble.RoadCut, DealEnd.NoCartCame, SideId.Cyan)]
    [InlineData(Trouble.PostBroken, DealEnd.PlaceLost, SideId.Orange)]
    public void ADealThatCannotBeKeptIsCalledOffAndNobodyLosesGoods(Trouble trouble, DealEnd end, SideId by)
    {
        var trade = TestOffers.Begin(changes: "modes.long_combined.Offers.PatienceSeconds=40");
        Match match = trade.Match;
        (int wood, int ore) = (trade.Has(SideId.Cyan, TestCarts.Wood), trade.Has(SideId.Orange, TestCarts.Ore));
        EntityId deal = trade.Agree(TestOffers.WoodForOre(30, 25, times: 2), hauled: trouble == Trouble.PartGone);
        if (trouble != Trouble.PartGone)
        {
            // The first load of two is there and the second one on its way.
            trade.RunUntil(() => trade.OffersOf(SideId.Cyan).Deals[0].Brought == 20 && (trouble != Trouble.CalledOffByHost || trade.CartState.Position.X > 0f && trade.CartState.Load != null), 90f);
        }

        switch (trouble)
        {
            case Trouble.CalledOffByDriver or Trouble.CalledOffByHost:
                match.Submit(by, MatchOrder.EndDeal(by, deal));
                break;
            case Trouble.NothingToBring:
                TestColonies.Empty(match, trade.Store, TestCarts.Wood);
                TestColonies.Empty(match, TestColonies.HqOf(match), TestCarts.Wood);
                wood = 20;
                break;
            case Trouble.RoadCut:
                trade.CutRoad();
                break;
            case Trouble.PostBroken:
                match.GetBuilding(trade.Post).TakeDamage(60, 0f);
                match.GetBuilding(trade.Post).Conditions.Break();
                Assert.False(trade.OffersOf(SideId.Orange).HasMarketPost);
                break;
        }

        List<DealEnded> heard = [];
        for (int i = 0; i < 60 * TickRate.TicksPerSecond && heard.Count == 0; i++)
        {
            heard = [.. match.Step().Events.OfType<DealEnded>()];
        }

        Assert.Equal([(SideId.Cyan, SideId.Orange, end, by), (SideId.Orange, SideId.Cyan, end, by)], heard.Select(ended => (ended.Side, ended.Other, ended.End, ended.By ?? SideId.Neutral)));
        if (trouble == Trouble.RoadCut)
        {
            trade.LayRoad();
        }

        trade.RunUntil(() => trade.OffersOf(SideId.Cyan).Deals.Count == 0 && trade.CartState.Load == null, 120f);
        Assert.Equal((wood, ore), (trade.Has(SideId.Cyan, TestCarts.Wood), trade.Has(SideId.Orange, TestCarts.Ore)));
    }
}
