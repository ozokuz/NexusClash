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
    public void EverySideStartsFromTheRulesStartingStockpile()
    {
        Match match = MatchStarting([new GoodAmount(new DefinitionId("wood"), 40), new GoodAmount(new DefinitionId("ore"), 20)]);

        Assert.Equal(new GoodAmounts(40, 20), match.Goods.Available(SideId.Cyan, GoodsContext.SideWide));
        Assert.Equal(new GoodAmounts(40, 20), match.Goods.Available(SideId.Orange, GoodsContext.SideWide));
    }

    [Fact]
    public void TheMatchSettingsStartingStockpileReplacesTheRules()
    {
        MatchStartSettings settings = new(MatchFormat.FreeForAllThree, 1) { StartingStockpile = new GoodAmounts(1, 2, 3, 4, 5) };
        Match match = new(settings, TestMatches.Definitions(), new DotRecastPathfinder(MapTerrain.CreateFlat(8, 8)));

        Assert.Equal(new GoodAmounts(1, 2, 3, 4, 5), match.Goods.Available(SideId.Lime, GoodsContext.SideWide));
    }

    [Fact]
    public void AnAffordableChargeSubtractsTheCost()
    {
        SideStockpiles goods = new([SideId.Cyan, SideId.Orange], new GoodAmounts(10, 10, 2, 0, 5));

        Assert.True(goods.CanAfford(SideId.Cyan, _atStation, new GoodAmounts(10, 4, ammo: 5)));
        Assert.True(goods.TryCharge(SideId.Cyan, _atStation, new GoodAmounts(10, 4, ammo: 5)));

        Assert.Equal(new GoodAmounts(0, 6, 2, 0, 0), goods.Available(SideId.Cyan, GoodsContext.SideWide));
    }

    [Fact]
    public void AnUnaffordableChargeIsRefusedAndChangesNothing()
    {
        SideStockpiles goods = new([SideId.Cyan, SideId.Orange], new GoodAmounts(10, 10));

        Assert.False(goods.CanAfford(SideId.Cyan, _atStation, new GoodAmounts(11, 11)));
        Assert.False(goods.TryCharge(SideId.Cyan, _atStation, new GoodAmounts(11, 11)));

        Assert.Equal(new GoodAmounts(10, 10), goods.Available(SideId.Cyan, _atStation));
    }

    [Fact]
    public void AShortageOfOneGoodRefusesTheWholeCharge()
    {
        SideStockpiles goods = new([SideId.Cyan, SideId.Orange], new GoodAmounts(50, 50, 0, 3));

        Assert.False(goods.TryCharge(SideId.Cyan, _atStation, new GoodAmounts(20, 20, metal: 4)));

        Assert.Equal(new GoodAmounts(50, 50, 0, 3), goods.Available(SideId.Cyan, _atStation));
    }

    [Fact]
    public void DepositsAddAndIgnoreZeroAndNegativeAmounts()
    {
        SideStockpiles goods = new([SideId.Cyan, SideId.Orange], new GoodAmounts(1, 1));

        goods.Deposit(SideId.Cyan, _atStation, GoodType.Wood, 5);
        goods.Deposit(SideId.Cyan, _atStation, GoodType.Ore, 0);
        goods.Deposit(SideId.Cyan, _atStation, GoodType.Ore, -3);
        goods.Deposit(SideId.Cyan, _atStation, new GoodAmounts(2, -7, ammo: 4));

        Assert.Equal(new GoodAmounts(8, 1, ammo: 4), goods.Available(SideId.Cyan, _atStation));
    }

    [Fact]
    public void SidesHoldTheirOwnGoods()
    {
        SideStockpiles goods = new([SideId.Cyan, SideId.Orange], new GoodAmounts(10, 10));

        goods.Deposit(SideId.Orange, _atStation, GoodType.Ammo, 3);
        goods.TryCharge(SideId.Cyan, _atStation, new GoodAmounts(10, 0));

        Assert.Equal(new GoodAmounts(0, 10), goods.Available(SideId.Cyan, _atStation));
        Assert.Equal(new GoodAmounts(10, 10, ammo: 3), goods.Available(SideId.Orange, _atStation));
    }

    [Fact]
    public void TheHashChangesWhenOneGoodChanges()
    {
        Match match = TestMatches.OnFlatGround();
        ulong before = match.ComputeStateHash();

        match.Goods.Deposit(SideId.Orange, GoodsContext.SideWide, GoodType.Metal, 1);

        Assert.NotEqual(before, match.ComputeStateHash());
    }

    [Fact]
    public void RestoringAKeyframePutsTheGoodsBack()
    {
        Match match = TestMatches.OnFlatGround();
        match.OverwriteGoods(SideId.Cyan, default);
        match.OverwriteGoods(SideId.Orange, default);
        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, new GoodAmounts(5, 6, 7, 8, 9));
        ulong hash = match.ComputeStateHash();
        SimulationKeyframe keyframe = match.CaptureKeyframe();

        match.Goods.TryCharge(SideId.Cyan, GoodsContext.SideWide, new GoodAmounts(5, 6));
        match.Goods.Deposit(SideId.Orange, GoodsContext.SideWide, GoodType.Ammo, 2);
        match.RestoreKeyframe(keyframe);

        Assert.Equal(hash, match.ComputeStateHash());
        Assert.Equal(new GoodAmounts(5, 6, 7, 8, 9), match.Goods.Available(SideId.Cyan, GoodsContext.SideWide));
        Assert.Equal(default, match.Goods.Available(SideId.Orange, GoodsContext.SideWide));
    }

    private static Match MatchStarting(ValueList<GoodAmount> stockpile)
    {
        MatchDefinitions shipped = TestMatches.Definitions();
        MatchDefinitions definitions = new(
            shipped.Rules with { StartingStockpile = stockpile },
            shipped.BotTuning,
            [.. shipped.Goods, new GoodRecord { Id = new DefinitionId("metal") }, new GoodRecord { Id = new DefinitionId("ammo") }],
            [],
            [],
            []);
        return new Match(new MatchStartSettings(MatchFormat.OneVsOne, 3), definitions, new DotRecastPathfinder(MapTerrain.CreateFlat(8, 8)));
    }
}
