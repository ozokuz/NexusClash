using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Every settlement a Side's Units use up Goods, which it takes from its Stockpile or has to buy.</summary>
public sealed class UpkeepTests
{
    [Fact]
    public void UpkeepComesOutOfTheStockpileOnceASettlement()
    {
        Match match = WithWorkers(3);

        TestEconomy.RunToSettlement(match);

        Assert.Equal(18, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Wood));
        Assert.Equal(Credits.Of(500), match.BooksOf(SideId.Cyan)!.Credits);
        Assert.Equal(20, match.Goods.Available(SideId.Orange, GoodsContext.SideWide, ShippedGoods.Wood));
    }

    [Fact]
    public void MissingUpkeepIsBoughtAtTodaysPrice()
    {
        Match match = WithWorkers(6);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 1));
        Credits cost = match.Market!.CostOf(ShippedGoods.Wood, 2);

        TestEconomy.RunToSettlement(match);

        Assert.Equal(0, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Wood));
        Assert.Equal(Credits.Of(500) - cost, match.BooksOf(SideId.Cyan)!.Credits);
        Assert.Equal(38, match.Market.ShelfOf(ShippedGoods.Wood));
    }

    /// <summary>What there is of the second Good fills in for the first, and what lacks of both is bought of the first.</summary>
    [Fact]
    public void UpkeepTakesItsOtherGoodBeforeAnythingIsBought()
    {
        MatchDefinitions definitions = TestEconomy.Definitions()
            .WithFaction(faction => faction with { Upkeep = new UpkeepRecord(ShippedGoods.Wood, 1) { OtherGood = ShippedGoods.Ore } });
        Match match = WithWorkers(TestEconomy.OnFlatGround(definitions), 6);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(wood: 1, ore: 3));
        Credits cost = match.Market!.CostOf(ShippedGoods.Wood, 2);

        TestEconomy.RunToSettlement(match);

        Assert.Equal(ShippedGoods.Of(), TestMatches.GoodsOf(match, SideId.Cyan));
        Assert.Equal(Credits.Of(500) - cost, match.BooksOf(SideId.Cyan)!.Credits);
    }

    /// <summary>A Side that can't pay goes below zero, and one that needs more than the Shelf holds gets the rest from outside; then it can't buy until it has earned.</summary>
    [Fact]
    public void ASideAlwaysPaysItsUpkeepAndGoesBelowZeroWhenItMust()
    {
        Match match = WithWorkers(6, TestEconomy.Economy with { OpeningCredits = 0, ShelfDriftPerMille = 0 });
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of());
        match.Market!.Take(ShippedGoods.Wood, 39);
        TestMatches.SetGoods(match, SideId.Cyan, ShippedGoods.Of(ore: 20));

        TestEconomy.RunToSettlement(match);

        Assert.True(match.BooksOf(SideId.Cyan)!.Credits < Credits.Of(-100), "Three Wood off the last of the Shelf are dear.");
        Assert.Equal(0, match.Market.ShelfOf(ShippedGoods.Wood));
        Assert.Equal(OrderRejection.NotEnoughCredits, TestEconomy.Buy(match, ShippedGoods.Ore, 1));
        Assert.Equal(OrderRejection.None, TestEconomy.Sell(match, ShippedGoods.Ore, 1));
    }

    private static Match WithWorkers(int count, EconomyRecord? economy = null) => WithWorkers(TestEconomy.OnFlatGround(economy), count);

    private static Match WithWorkers(Match match, int count)
    {
        for (int i = 0; i < count; i++)
        {
            match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new(-6f + (i * 2f), 0f, 0f));
        }

        return match;
    }
}
