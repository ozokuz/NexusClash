using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Weather;
using Xunit;

namespace NexusClash.Simulation.Tests.Offers;

/// <summary>Promises (<see cref="PromiseGoods"/>): part of the pay before the Goods, which are due before the next Storm.</summary>
public sealed class PromiseTests
{
    private static readonly DefinitionId _technology = new("standing_contracts");

    /// <summary>Whoever drives, whoever promised has part of its pay before it has anything to give, and all of it once that is there.</summary>
    [Theory]
    [InlineData(SideId.Cyan)]
    [InlineData(SideId.Orange)]
    public void WhoeverPromisesIsPaidInPartBeforeItHasTheGoods(SideId by)
    {
        (TestOffers? trade, DefinitionId promised, DefinitionId pay) = Begin(by);
        SideId payer = by == SideId.Cyan ? SideId.Orange : SideId.Cyan;
        (int before, int had) = (trade.Has(by, pay), trade.Has(payer, promised));
        EntityId store = by == SideId.Cyan ? trade.Store : trade.TheirStore;
        TestColonies.Empty(trade.Match, store, promised);
        Agree(trade, by, promised, pay);

        trade.RunUntil(() => trade.Has(by, pay) == before + 10, 120f);
        Assert.Equal(DealOf(trade).PromisedBy, by);
        Assert.Equal(had, trade.Has(payer, promised));

        trade.Match.StageGoods(store, StoreRole.Depot, [new GoodAmount(promised, 30)]);
        if (by == SideId.Orange)
        {
            trade.SetOut(20);
        }

        trade.RunUntil(() => trade.OffersOf(SideId.Cyan).Deals.Count == 0, 200f);
        Assert.Equal((before + 20, had + 20), (trade.Has(by, pay), trade.Has(payer, promised)));
        Assert.Equal(1, trade.OffersOf(payer).Partners.Single().Kept);
        Assert.Equal(1, TestResearch.NoteOf(trade.Match, _technology).Progress + (by == SideId.Cyan ? 1 : 0));
    }

    [Fact]
    public void ABrokenPromiseKeepsItsAdvanceAndCostsTheTrustOfWhoeverPaidIt()
    {
        (TestOffers? trade, DefinitionId promised, DefinitionId pay) = Begin(SideId.Cyan);
        int before = trade.Has(SideId.Cyan, pay);
        TestColonies.Empty(trade.Match, trade.Store);
        Agree(trade, SideId.Cyan, promised, pay);
        trade.RunUntil(() => trade.Has(SideId.Cyan, pay) == before + 10, 120f);

        trade.Match.StageWeather(WeatherPhase.Storm);
        List<TickEvent> events = [];
        Assert.True(TestMatches.RunUntil(trade.Match, () => events.OfType<DealEnded>().Any(), 5f, events));
        Assert.All(events.OfType<DealEnded>(), ended => Assert.Equal((DealEnd.Late, SideId.Cyan), (ended.End, ended.By)));
        Assert.Equal(before + 10, trade.Has(SideId.Cyan, pay));

        trade.Match.StageWeather(WeatherPhase.Calm);
        TestMatches.RunTicks(trade.Match, 1);
        Assert.True(trade.OffersOf(SideId.Cyan).Partners.Single().Distrusts);
        Assert.Equal(OrderRejection.WordIsBroken, trade.Make(Promise(SideId.Orange, promised, pay)).Rejection);
        trade.Match.StageGoods(trade.Store, StoreRole.Depot, [new GoodAmount(promised, 30)]);
        Assert.True(trade.Make(Promise(SideId.Orange, promised, pay) with { IsPromise = false }).Succeeded);
    }

    [Fact]
    public void OnlyWhoeverLearnedItCanPromiseAnything()
    {
        var trade = TestOffers.Begin();
        Assert.Equal(OrderRejection.NeedsTechnology, trade.Make(Promise(SideId.Orange, TestCarts.Wood, TestCarts.Ore)).Rejection);
    }

    private static DealState DealOf(TestOffers trade) => trade.Match.Dealings!.Deals.Single();

    private static OfferTerms Promise(SideId to, DefinitionId promised, DefinitionId pay) => new(to, [OfferItem.Of(promised, 20)], [OfferItem.Of(pay, 20)]) { IsPromise = true };

    private static (TestOffers Trade, DefinitionId Promised, DefinitionId Pay) Begin(SideId by)
    {
        var trade = TestOffers.Begin();
        trade.Match.StageTechnologies(by, _technology);
        trade.Match.StageWeather(WeatherPhase.Calm);
        return by == SideId.Cyan ? (trade, TestCarts.Wood, TestCarts.Ore) : (trade, TestCarts.Ore, TestCarts.Wood);
    }

    private static void Agree(TestOffers trade, SideId by, DefinitionId promised, DefinitionId pay)
    {
        SideId payer = by == SideId.Cyan ? SideId.Orange : SideId.Cyan;
        OrderOutcome made = trade.Make(Promise(payer, promised, pay), by);
        Assert.True(made.Succeeded, $"No offer: {made.Rejection}.");
        Assert.True(trade.Answer(made.Created, by: payer).Succeeded);
        if (by == SideId.Cyan)
        {
            trade.SetOut(20);
        }
    }
}
