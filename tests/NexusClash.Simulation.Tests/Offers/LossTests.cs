using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;
using Xunit;

namespace NexusClash.Simulation.Tests.Offers;

/// <summary>Who bears it when Goods of a deal are lost on the way, and what becomes of a deal that one of the two robs.</summary>
public sealed class LossTests
{
    /// <summary>Whoever sends has to send them again, or whoever is to get them goes without. The Cart is lost with 20 on it, once each way.</summary>
    [Theory]
    [InlineData(OfferRisk.Sender, false, -40, 20, 20, -20)]
    [InlineData(OfferRisk.Receiver, false, -20, 0, 20, -20)]
    [InlineData(OfferRisk.Sender, true, -20, 20, 20, -40)]
    [InlineData(OfferRisk.Receiver, true, -20, 20, 0, -20)]
    public void TheDealSaysWhoBearsTheLoss(OfferRisk risk, bool isHomeward, int ourWood, int theirWood, int ourOre, int theirOre)
    {
        var trade = TestOffers.Begin();
        Match match = trade.Match;
        match.AddCart(SideId.Cyan, trade.Store);
        TestColonies.WorkerBeside(match, trade.Store, new Vector3(-2f, 0f, 3f));
        int[] before = Held(trade);
        trade.Agree(TestOffers.WoodForOre(20, 20, risk: risk));
        trade.RunUntil(() => match.Fleet!.Carts.Any(cart => cart.Load?.Good == (isHomeward ? TestCarts.Ore : TestCarts.Wood) && cart.IsOnRoad), 120f);
        EntityId lost = match.Fleet!.Carts.First(cart => cart.Load != null).Id;

        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.DebugDestroy(SideId.Cyan, lost)).Succeeded);
        if (isHomeward && risk == OfferRisk.Sender)
        {
            Assert.Equal(20, trade.OffersOf(SideId.Orange).Deals[0].Owed);
            trade.SetOut(20);
        }

        trade.RunUntil(() => trade.OffersOf(SideId.Cyan).Deals.Count == 0, 200f);
        Assert.Equal([ourWood, theirWood, ourOre, theirOre], Held(trade).Zip(before, (now, then) => now - then));
        Assert.Equal(1, trade.OffersOf(SideId.Cyan).Partners[0].Kept);
    }

    public enum Robbery
    {
        TakesFromTheCart,
        KillsThePuller,
        DestroysTheCart,
    }

    /// <summary>The partner can't get for nothing what it was to pay for: its hand on the Cart ends the deal, whoever bears a loss, and the other remembers.</summary>
    [Theory]
    [InlineData(Robbery.TakesFromTheCart)]
    [InlineData(Robbery.KillsThePuller)]
    [InlineData(Robbery.DestroysTheCart)]
    public void APartnerWhoRobsTheCartEndsTheDealAsARobber(Robbery robbery)
    {
        var trade = TestOffers.Begin(changes: "modes.long_combined.Carts.MaxHp=5");
        Match match = trade.Match;
        trade.Agree(TestOffers.WoodForOre(20, 20, risk: OfferRisk.Receiver));
        trade.RunUntil(() => trade.CartState is { Load: not null, IsOnRoad: true }, 90f);
        UnitState puller = match.GetUnit(trade.CartState.Puller);
        puller.TakeDamage(puller.Hp - 1);
        EntityId robber = robbery == Robbery.TakesFromTheCart ? Raider(match, SideId.Orange, trade.CartState.Position + new Vector3(3f, 0f, -2f))
            : TestCaster.Shooter(match, SideId.Orange, trade.CartState.Position + new Vector3(4f, 0f, -3f));
        (MatchOrderKind kind, EntityId target) = robbery switch
        {
            Robbery.TakesFromTheCart => (MatchOrderKind.Steal, trade.Cart),
            Robbery.KillsThePuller => (MatchOrderKind.Attack, puller.Id),
            _ => (MatchOrderKind.Attack, trade.Cart),
        };
        match.Submit(SideId.Orange, MatchOrder.ForUnits(kind, SideId.Orange, [robber], target));

        DealEnded ended = Heard(match);

        Assert.Equal((DealEnd.Robbed, SideId.Orange), (ended.End, ended.By));
        Assert.True(trade.OffersOf(SideId.Cyan).Partners[0].HasRobbed);
        Assert.False(trade.OffersOf(SideId.Orange).Partners[0].HasRobbed);
    }

    /// <summary>Whoever robs a Market Post stops its deals. The guest gets back what is still there of its own, and no more than that.</summary>
    [Fact]
    public void ARobbedMarketPostStopsItsDeals()
    {
        var trade = TestOffers.Begin();
        Match match = trade.Match;
        trade.Agree(TestOffers.WoodForOre(40, 40));
        trade.RunUntil(() => trade.OffersOf(SideId.Cyan).Deals[0].Brought == 20 && trade.CartState.Load == null && trade.CartState.Position.X < 0f, 120f);
        EntityId raider = Raider(match, SideId.Cyan, new Vector3(8f, 0f, 20f));
        match.Submit(SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Steal, SideId.Cyan, [raider], trade.Post));

        DealEnded ended = Heard(match);

        Assert.Equal((DealEnd.Robbed, SideId.Cyan), (ended.End, ended.By));
        Assert.True(trade.OffersOf(SideId.Orange).Partners[0].HasRobbed);
        trade.RunUntil(() => trade.OffersOf(SideId.Cyan).Deals.Count == 0 && trade.CartState.Load == null, 120f);
        Assert.Equal(0, match.Stores!.HeldAt(trade.Post, StoreRole.Guests, TestCarts.Wood));
    }

    /// <summary>Of two deals over the same Good the one whose Cart is loading gets that much, and the other finds less: the two never count on more than lies there.</summary>
    [Fact]
    public void WhatIsRobbedWhileACartLoadsIsMissedByTheDealThatWaits()
    {
        var trade = TestOffers.Begin(changes: ["modes.long_combined.Carts.LoadSeconds=15", "modes.long_combined.Offers.MostCarts=1"]);
        Match match = trade.Match;
        EntityId waiting = trade.Agree(TestOffers.WoodForOre(20, 40));
        trade.RunUntil(() => Deal(waiting).Bought > 0, 200f);
        trade.CartState.IsBroken = true;
        match.AddCart(SideId.Cyan, trade.Store);
        TestColonies.WorkerBeside(match, trade.Store, new Vector3(-2f, 0f, 3f));
        Assert.True(trade.Make(TestOffers.WoodForOre(20, 20)) is { Succeeded: true } made && trade.Answer(made.Created).Succeeded);
        trade.SetOut(20);
        DealState loading = match.Dealings!.Deals[^1];
        trade.RunUntil(() => match.Stores!.HeldAt(trade.Post, StoreRole.Guests, TestCarts.Ore) == 60 && match.CartsOn(loading).Exists(cart => match.Stores.HaulOf(cart.Id) is { FromRole: StoreRole.Guests }), 200f);
        EntityId raider = Raider(match, SideId.Cyan, new Vector3(8f, 0f, 17f));
        match.Submit(SideId.Cyan, MatchOrder.ForUnits(MatchOrderKind.Steal, SideId.Cyan, [raider], trade.Post));
        trade.RunUntil(() => match.Stores!.HeldAt(trade.Post, StoreRole.Guests, TestCarts.Ore) < 60, 14f);
        Assert.Contains(match.CartsOn(loading), cart => match.Stores!.HaulOf(cart.Id) is { FromRole: StoreRole.Guests });

        trade.RunUntil(() => loading.Bought == 0, 60f);
        Assert.Equal(match.Stores!.HeldAt(trade.Post, StoreRole.Guests, TestCarts.Ore), Deal(waiting).Bought);

        DealState Deal(EntityId id) => match.Dealings!.DealOf(id)!;
    }

    private static DealEnded Heard(Match match)
    {
        List<DealEnded> heard = [];
        for (int i = 0; i < 40 * TickRate.TicksPerSecond && heard.Count == 0; i++)
        {
            heard = [.. match.Step().Events.OfType<DealEnded>()];
        }

        Assert.Null(match.FindGoodsError());
        Assert.Equal([SideId.Cyan, SideId.Orange], heard.Select(ended => ended.Side));
        return heard[0];
    }

    private static int[] Held(TestOffers trade) =>
        [trade.Has(SideId.Cyan, TestCarts.Wood), trade.Has(SideId.Orange, TestCarts.Wood), trade.Has(SideId.Cyan, TestCarts.Ore), trade.Has(SideId.Orange, TestCarts.Ore)];

    private static EntityId Raider(Match match, SideId side, Vector3 at) => match.SpawnUnit(side, match.Definitions.Units.First(unit => unit.Stealing is { GoesBack: false }).Id, at);
}
