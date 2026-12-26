using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Trading round a price that a card moved: what a Side bought brings no more than it cost, what it made brings what everybody's does.</summary>
public sealed class MovedPriceTradeTests
{
    private static readonly DefinitionId[] _traded = [ShippedGoods.Wood, ShippedGoods.Ore, ShippedGoods.Crystal];
    private static readonly DefinitionId _good = ShippedGoods.Crystal;
    private static readonly DefinitionId[] _cards = [TestMarketSchemes.Dearer, TestMarketSchemes.Cheaper];

    /// <summary>
    /// Two partners who start with nothing and buy, sell, borrow, bring back, send each other and play free cards on prices as they like never have more Credits than before once they have nothing again.
    /// With one of them doing it all, no Side does alone either.
    /// </summary>
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 1)]
    [InlineData(4, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    [InlineData(4, 2)]
    public void NoSequenceOfTradesAndCardsEarnsCredits(int seed, int traders)
    {
        Random random = new(seed);
        Match match = WithOffices();
        SideId[] sides = [.. new[] { SideId.Cyan, TestPartners.Partner }.Take(traders)];
        Credits before = CreditsOf(match, sides);
        for (int round = 0; round < 12; round++)
        {
            for (int i = 0; i < 12; i++)
            {
                SideId side = sides[random.Next(traders)];
                DefinitionId good = _traded[random.Next(_traded.Length)];
                int amount = random.Next(1, 30);
                _ = random.Next(10) switch
                {
                    < 4 => TestEconomy.Buy(match, good, amount, side),
                    < 6 => TestEconomy.Sell(match, good, amount, side),
                    < 7 => TestMatches.Order(match, side, random.Next(2) == 0 ? MatchOrder.BorrowGood(side, good) : MatchOrder.ReturnLoan(side)).Rejection,
                    < 8 when traders > 1 => TestPartners.SendGoods(match, side, sides.Single(other => other != side), good, amount),
                    _ => TestMarketSchemes.PlayOn(match, side, _cards[random.Next(_cards.Length)], good),
                };
                TestMatches.RunTicks(match, random.Next(3) == 0 ? random.Next(200) : 0);
            }

            SellAll(match, sides);
            Assert.True(CreditsOf(match, sides) <= before, $"Trading made {CreditsOf(match, sides) - before} Credits by round {round}.");
        }
    }

    /// <summary>What a Side bought before or during a card brings what it cost, however dear the Good is by then; what it made itself brings the price everybody sees. The Market says so beforehand.</summary>
    [Theory]
    [InlineData("test_dearer", false)]
    [InlineData("test_cheaper", true)]
    public void WhatWasBoughtRoundAMovedPriceBringsWhatItCostAndWhatWasMadeBringsThePrice(string card, bool isBoughtDuringIt)
    {
        Match match = TestMarketSchemes.OnFlatGround(economy: TestMarketSchemes.Economy with { ShelfDriftPerMille = 0 });
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(crystal: 5));
        DefinitionId scheme = new(card);
        if (isBoughtDuringIt)
        {
            TestMarketSchemes.PlayOn(match, SideId.Cyan, scheme, _good);
        }

        Credits had = TestLand.CreditsOf(match, SideId.Orange);
        Assert.Equal(OrderRejection.None, TestEconomy.Buy(match, _good, 10, SideId.Orange));
        Credits cost = had - TestLand.CreditsOf(match, SideId.Orange);
        if (isBoughtDuringIt)
        {
            // A rival makes it dear without any card.
            TestLand.RunSeconds(match, TestMarketSchemes.Seconds + TestMarketSchemes.AfterSeconds);
            Assert.Equal(OrderRejection.None, TestEconomy.Buy(match, _good, 9, SideId.Lime));
        }
        else
        {
            TestMarketSchemes.PlayOn(match, SideId.Cyan, scheme, _good);
        }

        // Nothing tells the others apart, so only the five it had bring what the price comes to once the ten are gone.
        Market market = match.Market!;
        GoodRecord good = market.Goods.Single(each => each.Id == _good);
        Credits made = MarketPrices.EarnedBy(good, market.PricedShelfOf(_good) + 10, 5, match.Mode.Economy!.SaleFeePerMille);
        Credits brings = SideCards.EarnedBy(TestDeals.Seen(match, SideId.Orange), match.Mode.Economy, SideId.Orange, good, market.PricedShelfOf(_good), 15);
        Credits before = TestLand.CreditsOf(match, SideId.Orange);
        Assert.Equal(OrderRejection.None, TestEconomy.Sell(match, _good, 15, SideId.Orange));

        Assert.Equal(brings, TestLand.CreditsOf(match, SideId.Orange) - before);
        Assert.InRange((brings - made).Hundredths, cost.Hundredths * 9 / 10, cost.Hundredths);
    }

    /// <summary>Goods bought cheaply that go into a Construction site come back with it as what they were.</summary>
    [Fact]
    public void ASiteThatIsTakenBackDoesNotMakeCheapGoodsDear()
    {
        Match match = TestMarketSchemes.OnFlatGround(economy: TestMarketSchemes.Economy with { ShelfDriftPerMille = 0 });
        (EntityId site, int wood, Credits cost) = SiteOfCheapWood(match);

        TestMatches.RunUntil(match, () => match.CardsInPlay.Count == 0, 30f);
        Assert.True(TestOrders.OnBuilding(match, MatchOrderKind.Deconstruct, site).Succeeded);

        Assert.Equal(wood, TestMatches.GoodsOf(match, SideId.Orange)[ShippedGoods.Wood]);
        Assert.InRange(match.EarnedBy(SideId.Orange, ShippedGoods.Wood, wood).Hundredths, 1, cost.Hundredths);
    }

    /// <summary>Who buys a building built with cheap Goods gets them back as what they were too, and the seller keeps no memory of them for its other buildings.</summary>
    [Fact]
    public void ABuildingThatIsSoldDoesNotMakeCheapGoodsDear()
    {
        Match match = TestMarketSchemes.OnFlatGround(economy: TestMarketSchemes.Economy with { ShelfDriftPerMille = 0 });
        (EntityId site, int wood, Credits cost) = SiteOfCheapWood(match);
        TestMatches.RunUntil(match, () => match.CardsInPlay.Count == 0, 30f);
        Assert.True(match.FinishConstruction(site));
        TestMatches.SetGoods(match, SideId.Lime, ShippedGoods.Of());
        TestMatches.Order(match, SideId.Orange, MatchOrder.OfferBuilding(SideId.Orange, site, 1));
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Lime, MatchOrder.BuyBuilding(SideId.Lime, site, 1)).Rejection);

        Assert.True(TestMatches.Order(match, SideId.Lime, MatchOrder.ForUnits(MatchOrderKind.Deconstruct, SideId.Lime, [], site)).Succeeded);
        TestLand.RunSeconds(match, TestLand.TakeDownSeconds + 1);

        int back = TestMatches.GoodsOf(match, SideId.Lime)[ShippedGoods.Wood];
        Assert.InRange(back, 1, wood);
        Assert.InRange(match.EarnedBy(SideId.Lime, ShippedGoods.Wood, back).Hundredths, 1, cost.Hundredths * back / wood);
    }

    /// <summary>Has Orange buy the Wood of a Warehouse at half its price and use it all for the site.</summary>
    private static (EntityId Site, int Wood, Credits Cost) SiteOfCheapWood(Match match)
    {
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of());
        Vector3 at = new(6f, 0f, 6f);
        EntityId worker = TestLand.WorkerAt(match, SideId.Orange, at);
        TestLand.Stake(match, worker, TestLand.Warehouse, at);
        Assert.True(TestMatches.RunUntil(match, () => match.Stakes.Count > 0, 5f));
        TestOrders.WalkTo(match, worker, -at);
        TestMarketSchemes.PlayOn(match, SideId.Cyan, TestMarketSchemes.Cheaper, ShippedGoods.Wood);
        int wood = match.Definitions.GetBuilding(TestLand.Warehouse).Cost[ShippedGoods.Wood];
        Credits had = TestLand.CreditsOf(match, SideId.Orange);
        Assert.Equal(OrderRejection.None, TestEconomy.Buy(match, ShippedGoods.Wood, wood, SideId.Orange));
        Credits cost = had - TestLand.CreditsOf(match, SideId.Orange);
        Assert.Equal(OrderRejection.None, TestMatches.Place(match, SideId.Orange, TestLand.Warehouse, at).Rejection);
        return (match.Buildings.Single(site => site.Side == SideId.Orange).Id, wood, cost);
    }

    private static void SellAll(Match match, SideId[] sides)
    {
        foreach (SideId side in sides)
        {
            if (match.DeskOf(side)!.Loan is Loan loan)
            {
                TestMatches.RunTicks(match, (int)(loan.DueAt - match.Tick) + 1);
            }
        }

        foreach (SideId side in sides)
        {
            foreach (DefinitionId good in _traded)
            {
                int stock = TestMatches.GoodsOf(match, side)[good];
                Assert.True(stock == 0 || TestEconomy.Sell(match, good, stock, side) == OrderRejection.None);
            }
        }
    }

    private static Credits CreditsOf(Match match, IEnumerable<SideId> sides) => sides.Aggregate(default(Credits), (sum, side) => sum + TestLand.CreditsOf(match, side));

    /// <summary>A 2v2 in which everybody has 5000 Credits, no Goods and a Broker's Office, and cards on prices cost nothing.</summary>
    private static Match WithOffices()
    {
        MatchDefinitions from = TestLand.Definitions(economy: TestMarketSchemes.Economy with { Partners = TestPartners.Economy.Partners, Brokerage = TestDeals.Brokerage, Buyouts = TestBuyouts.Buyouts with { ClosingBellSeconds = 100_000 } });
        Match match = TestLand.OnFlatGround(
            definitions: from.With(buildings: [.. from.Buildings, from.GetBuilding(TestMatches.Shed) with { Id = TestDeals.Office, IsBrokersOffice = true }]), format: MatchFormat.TwoVsTwo);
        float x = 0f;
        foreach (SideId side in MatchFormats.Sides(MatchFormat.TwoVsTwo))
        {
            TestDebt.Give(match, side, 5000, []);
            match.AddBuilding(side, TestDeals.Office, new Vector3(x, 0f, 0f));
            x += 6f;
        }

        return match;
    }
}
