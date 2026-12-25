using System.Numerics;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Economy;

/// <summary>Going below zero Credits by choice: how far, what it costs, and what happens at the limit.</summary>
public sealed class DebtTests
{
    private static readonly Vector3 _hq = new(-10f, 0f, 0f);

    [Fact]
    public void ASideBuysIntoDebtUpToHalfOfWhatItOwnsAndIsThenWorthNextToNothing()
    {
        // 20 Wood at 10 Credits: it may owe 100.
        Match match = Start(0, ShippedGoods.Of(wood: 20));
        Assert.Equal(Credits.Of(100), match.DebtLimitOf(SideId.Cyan));

        Assert.Equal(OrderRejection.DebtLimitReached, TestEconomy.Buy(match, ShippedGoods.Ore, 12));
        Assert.Equal(OrderRejection.None, TestEconomy.Buy(match, ShippedGoods.Ore, 5));

        // What it bought counts from now on, so it can go a little further each time, until there is no way on.
        int bought = 5;
        while (TestEconomy.Buy(match, ShippedGoods.Ore, 1) == OrderRejection.None)
        {
            bought++;
        }

        Assert.InRange(bought, 6, 30);
        Assert.Equal(OrderRejection.DebtLimitReached, TestEconomy.Buy(match, ShippedGoods.Crystal, 1));
        SideBooks books = match.BooksOf(SideId.Cyan)!;
        Assert.InRange((match.DebtLimitOf(SideId.Cyan) - books.Debt).Whole, 0, 30);
        TestLand.RunSeconds(match, 1);
        Assert.InRange(match.WorthOf(SideId.Cyan)!.Value.Worth.Whole, 0, 60);
    }

    [Fact]
    public void ACharterAndABuildingCanBeBoughtOnDebtButTheGoodsACharterTakesNoLongerCount()
    {
        Match match = Start(0, ShippedGoods.Of(wood: 25));
        match.AddBuilding(SideId.Cyan, TestMatches.Hq, _hq);
        EntityId warehouse = match.AddBuilding(SideId.Orange, TestLand.Warehouse, new Vector3(6f, 0f, 0f));
        Assert.True(TestMatches.Order(match, SideId.Orange, MatchOrder.OfferBuilding(SideId.Orange, warehouse, 50)).Succeeded);
        Credits hq = match.DebtLimitOf(SideId.Cyan) - Credits.Of(125);

        // The Charter costs 100 Credits and 10 Wood, which takes 50 off the limit.
        TestDebt.Give(match, SideId.Cyan, (int)-(hq + Credits.Of(75)).Whole + 99, ShippedGoods.Of(wood: 25));
        Assert.Equal(OrderRejection.DebtLimitReached, TestMatches.Order(match, SideId.Cyan, MatchOrder.RaiseCharter(SideId.Cyan)).Rejection);
        Assert.Equal(25, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Wood));
        TestDebt.Give(match, SideId.Cyan, (int)-(hq + Credits.Of(75)).Whole + 100, ShippedGoods.Of(wood: 25));
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, MatchOrder.RaiseCharter(SideId.Cyan)).Rejection);
        Assert.Equal(match.DebtLimitOf(SideId.Cyan), match.BooksOf(SideId.Cyan)!.Debt);

        Assert.Equal(OrderRejection.DebtLimitReached, TestMatches.Order(match, SideId.Cyan, MatchOrder.BuyBuilding(SideId.Cyan, warehouse, 50)).Rejection);
        TestDebt.Give(match, SideId.Cyan, 0, []);
        Assert.Equal(OrderRejection.None, TestMatches.Order(match, SideId.Cyan, MatchOrder.BuyBuilding(SideId.Cyan, warehouse, 50)).Rejection);
        Assert.Equal(Credits.Of(50), match.BooksOf(SideId.Cyan)!.Debt);
    }

    /// <summary>A Line stops at zero, whatever the limit still allows.</summary>
    [Fact]
    public void LinesNeverBuyOnDebt()
    {
        Match match = Start(15, ShippedGoods.Of(wood: 60));
        TestMatches.Order(match, SideId.Cyan, MatchOrder.SetBuyLine(SideId.Cyan, ShippedGoods.Ore, 50, Credits.Of(1000)));

        TestLand.RunSeconds(match, 5);

        Assert.Equal(1, match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Ore));
        Assert.Equal(default, match.BooksOf(SideId.Cyan)!.Debt);
    }

    [Fact]
    public void InterestGrowsTheDebtUpToTheLimitAndNeverPastIt()
    {
        Match match = Start(-80, ShippedGoods.Of(wood: 20));

        TestEconomy.RunToSettlement(match);
        Assert.Equal(Credits.Of(88), match.BooksOf(SideId.Cyan)!.Debt);

        for (int i = 0; i < 5; i++)
        {
            TestEconomy.RunToSettlement(match);
        }

        Assert.Equal(Credits.Of(100), match.BooksOf(SideId.Cyan)!.Debt);
    }

    /// <summary>Upkeep is always paid, by a Side at its limit too. It comes before the interest of the same settlement.</summary>
    [Fact]
    public void UpkeepPushesASideIntoDebtAndEvenPastItsLimit()
    {
        Match match = Start(0, ShippedGoods.Of(ore: 10));
        for (int i = 0; i < 6; i++)
        {
            match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new(-6f + (i * 2f), 0f, 0f));
        }

        Credits upkeep = match.Market!.CostOf(ShippedGoods.Wood, 3);
        TestEconomy.RunToSettlement(match);
        Assert.Equal(upkeep + new Credits(upkeep.Hundredths / 10), match.BooksOf(SideId.Cyan)!.Debt);

        TestEconomy.RunToSettlement(match);
        TestEconomy.RunToSettlement(match);
        Credits debt = match.BooksOf(SideId.Cyan)!.Debt;
        Assert.True(debt > match.DebtLimitOf(SideId.Cyan));

        // Past it there is no interest: only the next Upkeep is added.
        upkeep = match.Market.CostOf(ShippedGoods.Wood, 3);
        TestEconomy.RunToSettlement(match);
        Assert.Equal(debt + upkeep, match.BooksOf(SideId.Cyan)!.Debt);
    }

    [Fact]
    public void FallingPricesPutASideOverItsLimitUntilItsProductionAndItsSalesBringItBack()
    {
        Match match = Start(-90, ShippedGoods.Of(wood: 20));
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, new Vector3(9.5f, 0f, 0.5f));
        match.AddBuilding(SideId.Cyan, TestLand.Warehouse, new Vector3(-4f, 0f, 0f));

        // Below the limit all that comes in stays.
        Unload(match, station, 5);
        Assert.Equal(25, WoodOf(match));

        // Orange floods the Market: Wood halves, and what is left of the limit goes with it.
        TestDebt.Give(match, SideId.Cyan, -(int)match.DebtLimitOf(SideId.Cyan).Whole, ShippedGoods.Of(wood: 25));
        Credits debt = match.BooksOf(SideId.Cyan)!.Debt;
        TestMatches.SetGoods(match, SideId.Orange, ShippedGoods.Of(wood: 60));
        Assert.Equal(OrderRejection.None, TestEconomy.Sell(match, ShippedGoods.Wood, 60, SideId.Orange));
        Assert.True(debt > match.DebtLimitOf(SideId.Cyan));
        Assert.Equal(OrderRejection.DebtLimitReached, TestEconomy.Buy(match, ShippedGoods.Wood, 1));

        // Of ten pieces in two loads three are sold: the thirds of one load count on into the next.
        int shelf = match.Market!.ShelfOf(ShippedGoods.Wood);
        Unload(match, station, 5);
        Unload(match, station, 5);
        Assert.Equal(25 + 7, WoodOf(match));
        Assert.Equal(shelf + 3, match.Market.ShelfOf(ShippedGoods.Wood));
        Assert.True(match.BooksOf(SideId.Cyan)!.Debt < debt);

        // Selling by hand is the way back.
        Assert.Equal(OrderRejection.None, TestEconomy.Sell(match, ShippedGoods.Wood, 30));
        Assert.True(match.BooksOf(SideId.Cyan)!.Debt < match.DebtLimitOf(SideId.Cyan));
        int wood = WoodOf(match);
        Unload(match, station, 5);
        Assert.Equal(wood + 5, WoodOf(match));
        Assert.Equal(OrderRejection.None, TestEconomy.Buy(match, ShippedGoods.Wood, 1));
    }

    /// <summary>A match in which Cyan has <paramref name="credits"/> and <paramref name="goods"/>, and no Units.</summary>
    private static Match Start(int credits, GoodAmounts goods)
    {
        Match match = TestDebt.OnFlatGround();
        TestDebt.Give(match, SideId.Cyan, credits, goods);
        return match;
    }

    private static int WoodOf(Match match) => match.Goods.Available(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Wood);

    /// <summary>A Worker brings <paramref name="cargo"/> Wood to <paramref name="station"/> and is gone again before any Upkeep.</summary>
    private static void Unload(Match match, EntityId station, int cargo)
    {
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, match.GetBuilding(station).Position + new Vector3(0f, 0f, 2.2f));
        match.SetWorkerCargo(worker, ShippedGoods.Wood, cargo);
        Assert.True(TestOrders.For(match, MatchOrderKind.DeliverCargo, [worker], station).Succeeded);
        Assert.True(TestMatches.RunUntil(match, () => match.IsUnitIdle(worker), 10f));
    }
}
