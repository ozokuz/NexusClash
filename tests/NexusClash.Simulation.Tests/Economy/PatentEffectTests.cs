using System;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>What the effects of single Patents do, each in a match in which one Side has been given it.</summary>
public sealed class PatentEffectTests
{
    /// <summary>A rival's Station saves the owner's Kitchen Ore as one of its own would, and a rival's chimney doesn't slow it. The preview of the building says so too.</summary>
    [Fact]
    public void RivalsBuildingsAreGoodNeighboursAndTheirChimneysBotherNobody()
    {
        CardRecord card = TestPatents.Card(TestPatents.First, new WelcomeRivalNeighbours());
        Match match = TestNeighbourhood.OnFlatGround(definitions: TestNeighbourhood.NeighbourDefinitions(TestNeighbourhood.Economy with { Patents = TestPatents.Patents(card) }));
        EntityId rival = match.AddBuilding(SideId.Orange, TestMatches.OreStation, TestNeighbourhood.East);
        match.AddBuilding(SideId.Orange, TestMatches.MetalFactory, TestNeighbourhood.West);
        match.GivePatent(TestPatents.First, SideId.Cyan);
        ValueList<NeighbourEffect> forecast = NeighbourhoodForecast.Of(
            TestDeals.Seen(match, SideId.Cyan), match.Definitions, match.Settings, SideId.Cyan, TestNeighbourhood.Kitchen, TestNeighbourhood.Middle, BuildRotation.Deg0);

        BuildingState kitchen = match.GetBuilding(match.AddBuilding(SideId.Cyan, TestNeighbourhood.Kitchen, TestNeighbourhood.Middle));

        Assert.Equal([new GoodNeighbour(rival, ShippedGoods.Ore)], match.GoodNeighboursOf(kitchen));
        Assert.False(match.IsSmoked(kitchen));
        Assert.Contains(new NeighbourEffect(rival, NeighbourEffectKind.HelpsNew, ShippedGoods.Ore), forecast);
        Assert.DoesNotContain(forecast, effect => effect.IsBad);

        // The rival gets nothing out of it, and a chimney of the owner's own still smokes.
        BuildingState theirs = match.GetBuilding(match.AddBuilding(SideId.Orange, TestNeighbourhood.Kitchen, TestNeighbourhood.South));
        Assert.Empty(match.GoodNeighboursOf(theirs));
        match.AddBuilding(SideId.Cyan, TestMatches.MetalFactory, TestNeighbourhood.North);
        Assert.True(match.IsSmoked(kitchen));
    }

    /// <summary>A Share its holder has by the clause costs half as much again as another held one; an open one and what anybody else holds cost what they did.</summary>
    [Fact]
    public void AShareItsOwnerHoldsCostsMoreToTake()
    {
        Match match = TestPatents.OnFlatGround(patents: TestPatents.Patents(TestPatents.Card(TestPatents.First, new RaiseHeldSharePrice(1500))));
        match.GivePatent(TestPatents.First, SideId.Cyan);
        TestBuyouts.Hold(match, SideId.Cyan, SideId.Lime, 1);
        TestLand.RunSeconds(match, 1);
        SharePrices prices = match.SharePricesOf(SideId.Lime)!.Value;
        Credits raised = new(prices.Open.Hundredths * 3);
        Assert.Equal((prices.Open, prices.Held, raised), (match.SharePriceOf(SideId.Lime, null), match.SharePriceOf(SideId.Lime, SideId.Lime), match.SharePriceOf(SideId.Lime, SideId.Cyan)));

        Credits before = TestLand.CreditsOf(match, SideId.Orange);
        Assert.Equal(OrderRejection.PriceChanged, Buy(prices.Held));
        Assert.Equal(OrderRejection.None, Buy(raised));
        Assert.Equal(raised, before - TestLand.CreditsOf(match, SideId.Orange));

        OrderRejection Buy(Credits most) => TestMatches.Order(match, SideId.Orange, MatchOrder.BuyShare(SideId.Orange, SideId.Lime, SideId.Cyan, most)).Rejection;
    }

    /// <summary>Twenty of its own bring what the first does, and the price falls for everybody when they land. What it bought goes first and brings what it always does.</summary>
    [Fact]
    public void WhatTheOwnerMadeSellsAtTheTopPriceAndMovesItLater()
    {
        Match match = OnMarket(new DelaySales(DelaySeconds));
        Market market = match.Market!;
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(crystal: 40));
        Credits first = market.EarnedBy(ShippedGoods.Crystal, 1);
        Assert.Equal(OrderRejection.PriceChanged, Sell(20, new Credits((first.Hundredths * 20) + 1)));
        Assert.Equal(new Credits(first.Hundredths * 20), EarnedFrom(match, SideId.Cyan, () => Assert.Equal(OrderRejection.None, Sell(20, new Credits(first.Hundredths * 20)))));
        Assert.Equal((20, first), (market.ShelfOf(ShippedGoods.Crystal), market.EarnedBy(ShippedGoods.Crystal, 1)));

        // Bought ones on top of twenty of its own.
        Assert.Equal(OrderRejection.None, TestEconomy.Buy(match, ShippedGoods.Crystal, 10));
        Assert.Equal(10, TestDeals.Seen(match, SideId.Cyan).SideOf(SideId.Cyan)!.Books!.Bought[ShippedGoods.Crystal]);
        Credits bought = market.EarnedBy(ShippedGoods.Crystal, 10);
        Assert.Equal(bought + first, EarnedFrom(match, SideId.Cyan, () => TestEconomy.Sell(match, ShippedGoods.Crystal, 11)));
        Assert.Equal(20, market.ShelfOf(ShippedGoods.Crystal));

        TestLand.RunSeconds(match, DelaySeconds + 1);
        Assert.Equal(41, market.ShelfOf(ShippedGoods.Crystal));

        OrderRejection Sell(int amount, Credits least) => TestMatches.Order(match, SideId.Cyan, MatchOrder.SellGood(SideId.Cyan, ShippedGoods.Crystal, amount, least)).Rejection;
    }

    /// <summary>Whoever starts with nothing, trades as it likes and has nothing again never has more Credits than before, late sales or not.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void TradingInCirclesEarnsNothingWithLateSalesEither(int seed)
    {
        Random random = new(seed);
        Match match = OnMarket(new DelaySales(DelaySeconds));
        DefinitionId[] traded = [ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal];
        Credits before = TestLand.CreditsOf(match, SideId.Cyan);
        for (int round = 0; round < 20; round++)
        {
            for (int i = 0; i < 8; i++)
            {
                DefinitionId good = traded[random.Next(traded.Length)];
                _ = random.Next(2) == 0 ? TestEconomy.Buy(match, good, random.Next(1, 25)) : TestEconomy.Sell(match, good, random.Next(1, 25));
                TestMatches.RunTicks(match, random.Next(3) == 0 ? random.Next(200) : 0);
            }

            foreach (DefinitionId good in traded)
            {
                TestEconomy.Sell(match, good, TestMatches.GoodsOf(match, SideId.Cyan)[good]);
            }

            Assert.True(TestLand.CreditsOf(match, SideId.Cyan) <= before);
        }
    }

    /// <summary>A rival's sale pays the owner of the brand a tenth, a partner's or its own doesn't, and the Good can't be changed.</summary>
    [Fact]
    public void ARivalPaysATenthOfWhatABrandedGoodBringsIt()
    {
        Match match = OnMarket(MatchFormat.TwoVsTwo, new BrandGood(100));
        SideId partner = MatchFormats.AlliesOf(MatchFormat.TwoVsTwo, SideId.Cyan).Single(side => side != SideId.Cyan);
        SideId rival = MatchFormats.Sides(MatchFormat.TwoVsTwo).First(side => side != partner && side != SideId.Cyan);
        Assert.Equal(OrderRejection.NotOnMarket, Name(match, ShippedGoods.Metal));
        Assert.Equal(OrderRejection.None, Name(match, ShippedGoods.Ore));
        Assert.Equal(OrderRejection.AlreadyNamed, Name(match, ShippedGoods.Wood));
        Assert.Equal(ShippedGoods.Ore, Assert.Single(TestDeals.Seen(match, rival).Cards).Named);

        foreach (SideId seller in (SideId[])[SideId.Cyan, partner, rival])
        {
            TestMatches.SetGoods(match, seller, ShippedGoods.Of(ore: 10));
            Credits all = match.Market!.EarnedBy(ShippedGoods.Ore, 10);
            Credits owner = TestLand.CreditsOf(match, SideId.Cyan);
            Credits share = seller == rival ? new Credits(all.Hundredths / 10) : default;
            Assert.Equal(all - share, match.EarnedBy(seller, ShippedGoods.Ore, 10));
            Assert.Equal(all - share, EarnedFrom(match, seller, () => TestEconomy.Sell(match, ShippedGoods.Ore, 10, seller)));
            Assert.Equal(seller == SideId.Cyan ? all : share, TestLand.CreditsOf(match, SideId.Cyan) - owner);
        }
    }

    /// <summary>A Kitchen without Ore makes its Soup of Wood alone while Wood stands in, and only a Raw resource can. Another one only after a while.</summary>
    [Fact]
    public void TheNamedRawResourceStandsInForOneThatIsMissing()
    {
        CardRecord card = TestPatents.Card(TestPatents.First, new ReplaceRawGoods(20));
        Match match = TestNeighbourhood.OnFlatGround(definitions: TestNeighbourhood.NeighbourDefinitions(TestNeighbourhood.Economy with { Patents = TestPatents.Patents(card) }));
        match.GivePatent(TestPatents.First, SideId.Cyan);
        match.AddBuilding(SideId.Cyan, TestNeighbourhood.Kitchen, TestNeighbourhood.Middle);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 9, ore: 1));
        TestMatches.RunTicks(match, 3 * TestNeighbourhood.CycleTicks);
        Assert.Equal((8, 0), (Stock(ShippedGoods.Wood), Stock(ShippedGoods.Ore)));

        Assert.Equal(OrderRejection.NotARawResource, Name(match, ShippedGoods.Metal));
        Assert.Equal(OrderRejection.None, Name(match, ShippedGoods.Wood));
        Assert.Equal(OrderRejection.NamingWait, Name(match, ShippedGoods.Ore));

        // Two Wood each.
        TestMatches.RunTicks(match, 6 * TestNeighbourhood.CycleTicks);
        Assert.Equal((0, 5), (Stock(ShippedGoods.Wood), Stock(ShippedGoods.Crystal)));
        TestLand.RunSeconds(match, 20);
        Assert.Equal(OrderRejection.None, Name(match, ShippedGoods.Ore));

        int Stock(DefinitionId good) => TestMatches.GoodsOf(match, SideId.Cyan)[good];
    }

    private const int DelaySeconds = 6;

    private static Match OnMarket(params CardEffect[] effects) => OnMarket(MatchFormat.OneVsOne, effects);

    /// <summary>A match in which Cyan has the Patent, everybody has 5000 Credits, and only trades move a price.</summary>
    private static Match OnMarket(MatchFormat format, params CardEffect[] effects)
    {
        Match match = TestPatents.OnFlatGround(format, TestPatents.Patents(TestPatents.Card(TestPatents.First, effects)), economy => economy with { ShelfDriftPerMille = 0 });
        match.GivePatent(TestPatents.First, SideId.Cyan);
        return match;
    }

    private static OrderRejection Name(Match match, DefinitionId good) =>
        TestMatches.Order(match, SideId.Cyan, MatchOrder.NameGood(SideId.Cyan, match.CardsInPlay.Single(card => card.Target.Side == SideId.Cyan).Id, good)).Rejection;

    private static Credits EarnedFrom(Match match, SideId side, Action sale)
    {
        Credits before = TestLand.CreditsOf(match, side);
        sale();
        return TestLand.CreditsOf(match, side) - before;
    }
}
