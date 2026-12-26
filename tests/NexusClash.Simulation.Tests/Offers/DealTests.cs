using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Offers;
using NexusClash.Simulation.Orders;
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
        TestOffers trade = TestOffers.Begin(haulers: 2);
        (int wood, int ore) = (trade.Has(SideId.Cyan, TestCarts.Wood), trade.Has(SideId.Orange, TestCarts.Ore));
        (int theirWood, int ourOre) = (trade.Has(SideId.Orange, TestCarts.Wood), trade.Has(SideId.Cyan, TestCarts.Ore));
        trade.Agree(TestOffers.WoodForOre(30, 25, times: 2), hauled: true);

        trade.RunUntil(() => trade.OffersOf(SideId.Cyan).Deals.Count == 0, 400f);

        Assert.Equal((wood - 60, theirWood + 60), (trade.Has(SideId.Cyan, TestCarts.Wood), trade.Has(SideId.Orange, TestCarts.Wood)));
        Assert.Equal((ore - 50, ourOre + 50), (trade.Has(SideId.Orange, TestCarts.Ore), trade.Has(SideId.Cyan, TestCarts.Ore)));
        Assert.Equal(1, trade.OffersOf(SideId.Orange).Partners.Single().Kept);
    }

    public enum Trouble
    {
        CalledOffByDriver,
        CalledOffByHost,
        PartGone,
        NothingToBring,
        RoadCut,
    }

    /// <summary>Whatever ends a deal in the middle of a round, both hear why, and each still has all that was its own.</summary>
    [Theory]
    [InlineData(Trouble.CalledOffByDriver, DealEnd.CalledOff, SideId.Cyan)]
    [InlineData(Trouble.CalledOffByHost, DealEnd.CalledOff, SideId.Orange)]
    [InlineData(Trouble.PartGone, DealEnd.GoodsMissing, SideId.Orange)]
    [InlineData(Trouble.NothingToBring, DealEnd.GoodsMissing, SideId.Cyan)]
    [InlineData(Trouble.RoadCut, DealEnd.NoCartCame, SideId.Cyan)]
    public void ADealThatCannotBeKeptIsCalledOffAndNobodyLosesGoods(Trouble trouble, DealEnd end, SideId by)
    {
        TestOffers trade = TestOffers.Begin(changes: "modes.long_combined.Offers.PatienceSeconds=40");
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
