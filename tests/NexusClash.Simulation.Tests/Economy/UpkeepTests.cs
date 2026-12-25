using System.Linq;
using System.Numerics;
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

    /// <summary>Who buys first pays least, so that is another Seat each time.</summary>
    [Fact]
    public void AnotherSideBuysItsUpkeepFirstEachSettlement()
    {
        Match match = WithWorkers(6);
        for (int i = 0; i < 6; i++)
        {
            match.SpawnUnit(SideId.Orange, TestMatches.Worker, new(-6f + (i * 2f), 0f, 6f));
        }

        bool[] cyanPaidLess = new bool[2];
        for (int i = 0; i < cyanPaidLess.Length; i++)
        {
            TestMatches.SetGoods(match, SideId.Cyan, []);
            TestMatches.SetGoods(match, SideId.Orange, []);
            (Credits cyan, Credits orange) = (match.BooksOf(SideId.Cyan)!.Credits, match.BooksOf(SideId.Orange)!.Credits);
            TestEconomy.RunToSettlement(match);
            cyanPaidLess[i] = cyan - match.BooksOf(SideId.Cyan)!.Credits < orange - match.BooksOf(SideId.Orange)!.Credits;
        }

        Assert.Equal([true, false], cyanPaidLess);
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

    /// <summary>On any Map, as a Farm needs no Deposit: a Farm and a Cookhouse feed their own crew and at least twice as many Units besides.</summary>
    [Fact]
    public void AFarmAndACookhouseFeedFarMoreUnitsThanWorkInThem()
    {
        DefinitionId mode = new("short_economy");
        DefinitionId rations = new("rations");
        MatchDefinitions shipped = ShippedDefinitions.Create();
        MatchDefinitions definitions = shipped.PlayedIn(shipped.ModeOrDefault(mode)).ReachableBy([ShippedElarans.Id], [], mode);
        Match match = new(
            new MatchStartSettings(MatchFormat.OneVsOne, 7) { Mode = mode, MapSize = new(48f, 48f), FogOfWar = false, Factions = [ShippedElarans.Id, ShippedElarans.Id] },
            definitions, TestMaps.FlatPathfinder(48, 48));
        Crewed("farm", new(-10f, 0f, 0f));
        EntityId cookhouse = Crewed("cookhouse", new(10f, 0f, 0f));
        int crew = match.UnitCountOf(SideId.Cyan);
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SwitchRecipe(SideId.Cyan, cookhouse, new DefinitionId("cookhouse_grain"))).Succeeded);
        UpkeepRecord upkeep = definitions.Factions[0].Upkeep!;

        // The first minute is for walking in, switching from Berries to Grain and the first harvest.
        TestLand.RunSeconds(match, 60);
        TestMatches.SetGoods(match, SideId.Cyan, []);
        TestLand.RunSeconds(match, 55);

        Assert.Equal(rations, upkeep.Good);
        int cooked = TestMatches.GoodsOf(match, SideId.Cyan)[rations];
        Assert.True(cooked >= upkeep.AmountFor(3 * crew), $"{cooked} Rations a minute don't feed three times {crew} Units.");

        EntityId Crewed(string building, Vector3 at)
        {
            EntityId id = match.AddBuilding(SideId.Cyan, new DefinitionId(building), at);
            int places = definitions.GetBuilding(new DefinitionId(building)).Places;
            EntityId[] workers = [.. Enumerable.Range(0, places).Select(i => match.SpawnUnit(SideId.Cyan, ShippedElarans.Worker, at + new Vector3(5f, 0f, i - 1f)))];
            Assert.True(TestOrders.For(match, MatchOrderKind.Crew, workers, id).Succeeded);
            return id;
        }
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
