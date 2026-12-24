using NexusClash.Simulation.Definitions;
using System.Numerics;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Production;

/// <summary>Metal and Munitions Factories charge their inputs when a cycle starts and deposit the output when it ends.</summary>
public sealed class AutomaticFactoryTests
{
    private static (Match Match, EntityId Factory) MatchWith(Simulation.Definitions.DefinitionId factory, GoodAmounts goods)
    {
        Match match = TestMatches.OnFlatGround();
        TestMatches.SetGoods(match, SideId.Cyan, goods);
        return (match, match.AddBuilding(SideId.Cyan, factory, new Vector3(5f, 0f, 5f)));
    }

    private static AutomaticFactoryState CycleOf(Match match, EntityId factory) => match.GetBuilding(factory).AutomaticFactory!;

    private static OrderOutcome Pause(Match match, EntityId factory, bool paused) =>
        TestOrders.OnBuilding(match, MatchOrderKind.PauseAutomaticFactory, factory, paused ? 1 : 0);

    [Fact]
    public void AMetalFactoryChargesOreAtCycleStartAndDepositsMetalAtTheEnd()
    {
        (Match match, EntityId factory) = MatchWith(TestMatches.MetalFactory, ShippedGoods.Of(0, 3));

        TestMatches.RunTicks(match, 1);
        Assert.True(CycleOf(match, factory).IsProducing);
        Assert.Equal(ShippedGoods.Of(0, 1), TestMatches.GoodsOf(match, SideId.Cyan));

        TestMatches.RunTicks(match, 4 * TickRate.TicksPerSecond - 2);
        Assert.Equal(0, TestMatches.GoodsOf(match, SideId.Cyan).Metal);
        TestMatches.RunTicks(match, 2);
        Assert.Equal(ShippedGoods.Of(0, 1, 0, 1), TestMatches.GoodsOf(match, SideId.Cyan));
    }

    [Fact]
    public void AMunitionsFactoryTurnsMetalAndCrystalIntoAmmo()
    {
        (Match match, EntityId factory) = MatchWith(TestMatches.MunitionsFactory, ShippedGoods.Of(0, 0, 1, 1));

        TestMatches.RunTicks(match, 5 * TickRate.TicksPerSecond + 1);

        Assert.Equal(ShippedGoods.Of(0, 0, 0, 0, 5), TestMatches.GoodsOf(match, SideId.Cyan));
        AutomaticFactoryState cycle = CycleOf(match, factory);
        Assert.False(cycle.IsProducing);
        Assert.Equal(ProductionBlock.MissingGoods, cycle.Block);
        Assert.Equal(ShippedGoods.Of(0, 0, 1, 1), cycle.Missing);
    }

    [Fact]
    public void TwoFactoriesCompetingForOneCyclesInputsNeverDriveTheGoodsNegative()
    {
        (Match match, EntityId first) = MatchWith(TestMatches.MetalFactory, ShippedGoods.Of(0, 2));
        EntityId second = match.AddBuilding(SideId.Cyan, TestMatches.MetalFactory, new Vector3(-5f, 0f, -5f));

        TestMatches.RunTicks(match, 1);

        Assert.True(CycleOf(match, first).IsProducing);
        Assert.False(CycleOf(match, second).IsProducing);
        Assert.Equal(default, TestMatches.GoodsOf(match, SideId.Cyan));
    }

    [Fact]
    public void AShortageBlocksUntilTheInputsArrive()
    {
        (Match match, EntityId factory) = MatchWith(TestMatches.MetalFactory, ShippedGoods.Of(0, 1));

        TestMatches.RunTicks(match, 10);
        AutomaticFactoryState cycle = CycleOf(match, factory);
        Assert.False(cycle.IsProducing);
        Assert.Equal(ShippedGoods.Of(0, 1), cycle.Missing);

        match.Goods.Deposit(SideId.Cyan, GoodsContext.SideWide, ShippedGoods.Ore, 1);
        TestMatches.RunTicks(match, 1);
        Assert.True(cycle.IsProducing);
        Assert.Equal(ProductionBlock.None, cycle.Block);
    }

    [Fact]
    public void APausedFactoryStartsNoCycleAndHoldsARunningOne()
    {
        (Match match, EntityId factory) = MatchWith(TestMatches.MetalFactory, ShippedGoods.Of(0, 10));
        Assert.True(Pause(match, factory, true).Succeeded);

        TestMatches.RunTicks(match, 10);
        Assert.False(CycleOf(match, factory).IsProducing);
        Assert.Equal(10, TestMatches.GoodsOf(match, SideId.Cyan).Ore);

        Pause(match, factory, false);
        Assert.True(CycleOf(match, factory).IsProducing);
        TestMatches.RunTicks(match, 30);
        float elapsed = CycleOf(match, factory).Elapsed;
        Pause(match, factory, true);
        TestMatches.RunTicks(match, 200);
        Assert.Equal(elapsed, CycleOf(match, factory).Elapsed);
        Assert.Equal(0, TestMatches.GoodsOf(match, SideId.Cyan).Metal);
    }

    [Fact]
    public void AKeyframeMidCycleRestoresIt()
    {
        (Match match, EntityId factory) = MatchWith(TestMatches.MetalFactory, ShippedGoods.Of(0, 10));
        TestMatches.RunTicks(match, 40);
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        float elapsed = CycleOf(match, factory).Elapsed;

        TestMatches.RunTicks(match, 300);
        match.RestoreKeyframe(keyframe);

        Assert.Equal(keyframe.StateHash, match.ComputeStateHash());
        Assert.True(CycleOf(match, factory).IsProducing);
        Assert.Equal(elapsed, CycleOf(match, factory).Elapsed);
    }
}
