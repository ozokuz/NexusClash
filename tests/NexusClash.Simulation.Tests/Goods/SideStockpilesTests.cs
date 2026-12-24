using System;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Goods;

/// <summary>A match's Goods, reached only through <see cref="ILogistics"/>: charges, refusals, deposits, keyframes and the hash.</summary>
public sealed class SideStockpilesTests
{
    private static readonly GoodsContext _atStation = GoodsContext.At(new Vector3(4f, 0f, 6f));

    [Fact]
    public void EverySideStartsWithItsFactionsOpeningGoods()
    {
        Match match = MatchStarting([new GoodAmount(new DefinitionId("wood"), 40), new GoodAmount(new DefinitionId("ore"), 20)]);

        Assert.Equal(ShippedGoods.Of(40, 20), match.Goods.Available(SideId.Cyan, GoodsContext.SideWide));
        Assert.Equal(ShippedGoods.Of(40, 20), match.Goods.Available(SideId.Orange, GoodsContext.SideWide));
    }

    [Fact]
    public void TheStartingResourcesSettingScalesTheOpeningGoodsRoundingDown()
    {
        MatchStartSettings settings = new(MatchFormat.FreeForAllThree, 1) { StartingResourcesMultiplier = 0.5f };
        MatchDefinitions definitions = TestMatches.Definitions().WithFaction(faction => faction with { OpeningGoods = ShippedGoods.Of(41, 21, 7, 3, 24) });
        Match match = new(settings, definitions, new DotRecastPathfinder(MapTerrain.CreateFlat(8, 8)));

        Assert.Equal(ShippedGoods.Of(20, 10, 3, 1, 12), match.Goods.Available(SideId.Lime, GoodsContext.SideWide));
    }

    [Fact]
    public void AnAffordableChargeSubtractsTheCost()
    {
        SideStockpiles goods = Stockpiles(ShippedGoods.Of(10, 10, 2, 0, 5));

        Assert.True(goods.CanAfford(SideId.Cyan, _atStation, ShippedGoods.Of(10, 4, ammo: 5)));
        Assert.True(goods.TryCharge(SideId.Cyan, _atStation, ShippedGoods.Of(10, 4, ammo: 5)));

        Assert.Equal(ShippedGoods.Of(0, 6, 2, 0, 0), goods.Available(SideId.Cyan, GoodsContext.SideWide));
    }

    [Fact]
    public void AnUnaffordableChargeIsRefusedAndChangesNothing()
    {
        SideStockpiles goods = Stockpiles(ShippedGoods.Of(10, 10));

        Assert.False(goods.CanAfford(SideId.Cyan, _atStation, ShippedGoods.Of(11, 11)));
        Assert.False(goods.TryCharge(SideId.Cyan, _atStation, ShippedGoods.Of(11, 11)));

        Assert.Equal(ShippedGoods.Of(10, 10), goods.Available(SideId.Cyan, _atStation));
    }

    [Fact]
    public void AShortageOfOneGoodRefusesTheWholeCharge()
    {
        SideStockpiles goods = Stockpiles(ShippedGoods.Of(50, 50, 0, 3));

        Assert.False(goods.TryCharge(SideId.Cyan, _atStation, ShippedGoods.Of(20, 20, metal: 4)));

        Assert.Equal(ShippedGoods.Of(50, 50, 0, 3), goods.Available(SideId.Cyan, _atStation));
    }

    [Fact]
    public void DepositsAddAndIgnoreZeroAndNegativeAmounts()
    {
        SideStockpiles goods = Stockpiles(ShippedGoods.Of(1, 1));

        goods.Deposit(SideId.Cyan, _atStation, ShippedGoods.Wood, 5);
        goods.Deposit(SideId.Cyan, _atStation, ShippedGoods.Ore, 0);
        goods.Deposit(SideId.Cyan, _atStation, ShippedGoods.Ore, -3);
        goods.Deposit(SideId.Cyan, _atStation, ShippedGoods.Of(2, -7, ammo: 4));

        Assert.Equal(ShippedGoods.Of(8, 1, ammo: 4), goods.Available(SideId.Cyan, _atStation));
    }

    [Fact]
    public void SidesHoldTheirOwnGoods()
    {
        SideStockpiles goods = Stockpiles(ShippedGoods.Of(10, 10));

        goods.Deposit(SideId.Orange, _atStation, ShippedGoods.Ammo, 3);
        goods.TryCharge(SideId.Cyan, _atStation, ShippedGoods.Of(10, 0));

        Assert.Equal(ShippedGoods.Of(0, 10), goods.Available(SideId.Cyan, _atStation));
        Assert.Equal(ShippedGoods.Of(10, 10, ammo: 3), goods.Available(SideId.Orange, _atStation));
    }

    [Fact]
    public void TheHashChangesWhenOneGoodChanges()
    {
        Match match = TestMatches.OnFlatGround();
        ulong before = match.ComputeStateHash();

        match.Goods.Deposit(SideId.Orange, GoodsContext.SideWide, ShippedGoods.Metal, 1);

        Assert.NotEqual(before, match.ComputeStateHash());
    }

    [Fact]
    public void RestoringAKeyframePutsTheGoodsBack()
    {
        Match match = TestMatches.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, default);
        TestMatches.SetGoods(match, SideId.Orange, default);
        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Of(5, 6, 7, 8, 9));
        ulong hash = match.ComputeStateHash();
        SimulationKeyframe keyframe = match.CaptureKeyframe();

        match.Goods.TryCharge(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Of(5, 6));
        match.Goods.Deposit(SideId.Orange, GoodsContext.SideWide, ShippedGoods.Ammo, 2);
        Assert.Equal(ShippedGoods.Of(ammo: 2), match.Goods.Available(SideId.Orange, GoodsContext.SideWide));
        match.RestoreKeyframe(keyframe);

        Assert.Equal(hash, match.ComputeStateHash());
        Assert.Equal(ShippedGoods.Of(5, 6, 7, 8, 9), match.Goods.Available(SideId.Cyan, GoodsContext.SideWide));
        Assert.Equal(default, match.Goods.Available(SideId.Orange, GoodsContext.SideWide));
    }

    [Fact]
    public void ReadingWhatASideHasAgainAllocatesNothing()
    {
        Match match = TestMatches.OnFlatGround();
        match.Goods.Available(SideId.Cyan, GoodsContext.SideWide);
        match.FactionOf(SideId.Orange);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            match.Goods.Available(SideId.Cyan, GoodsContext.SideWide);
            match.FactionOf(SideId.Orange);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static SideStockpiles Stockpiles(GoodAmounts each) =>
        new([SideId.Cyan, SideId.Orange], TestMatches.Definitions().Goods, [each, each]);

    private static Match MatchStarting(GoodAmounts stockpile)
    {
        MatchDefinitions definitions = TestMatches.Definitions().WithFaction(faction => faction with { OpeningGoods = stockpile });
        return new Match(new MatchStartSettings(MatchFormat.OneVsOne, 3), definitions, new DotRecastPathfinder(MapTerrain.CreateFlat(8, 8)));
    }
}
