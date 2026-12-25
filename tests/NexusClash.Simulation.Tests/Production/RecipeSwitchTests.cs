using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Production;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Victory;
using NexusClash.Simulation.Views;
using static NexusClash.Simulation.Tests.Shared.TestRecipes;

namespace NexusClash.Simulation.Tests.Production;

/// <summary>A factory with several recipes runs one; an order switches it, which loses the running cycle and takes a while.</summary>
public sealed class RecipeSwitchTests
{
    private static AutomaticFactoryState CycleOf(Match match, EntityId factory) => match.GetBuilding(factory).AutomaticFactory!;

    private static GoodAmounts Goods(Match match) => TestMatches.GoodsOf(match, SideId.Cyan);

    [Fact]
    public void ASwitchLosesTheRunningBatchAndThenMakesEveryOutputOfTheOtherRecipe()
    {
        Match match = OnFlatGround(ShippedGoods.Of(wood: 1, ore: 3), out EntityId works);
        TestMatches.RunTicks(match, Ticks(2f));
        Assert.Equal(Plain, CycleOf(match, works).Recipe);
        Assert.True(CycleOf(match, works).IsProducing);

        Assert.True(Switch(match, works, Rich).Succeeded);

        TestMatches.RunTicks(match, SwitchTicks - 2);
        Assert.Equal(ProductionBlock.Switching, CycleOf(match, works).Block);
        Assert.Equal(ShippedGoods.Of(wood: 1, ore: 1), Goods(match));

        TestMatches.RunTicks(match, Ticks(6f) + 4);
        Assert.Equal(ShippedGoods.Of(crystal: 2, metal: 3), Goods(match));
    }

    [Fact]
    public void ASecondSwitchTakesTheFullTimeAgain()
    {
        Match match = OnFlatGround(ShippedGoods.Of(wood: 9, ore: 9), out EntityId works);
        Switch(match, works, Rich);
        TestMatches.RunTicks(match, SwitchTicks / 2);

        Assert.Equal(OrderRejection.AlreadySet, Switch(match, works, Rich).Rejection);
        Assert.True(Switch(match, works, Plain).Succeeded);

        TestMatches.RunTicks(match, SwitchTicks - 2);
        Assert.True(CycleOf(match, works).IsSwitching);
        TestMatches.RunTicks(match, 4);
        Assert.True(CycleOf(match, works).IsProducing);
    }

    /// <summary>What holds a factory up, and pausing or hitting it again on the way, changes nothing about the switch, nor does the switch about that.</summary>
    [Theory]
    [InlineData(Holdup.Paused)]
    [InlineData(Holdup.NoCrew)]
    [InlineData(Holdup.UnderAttack)]
    public void ASwitchTakesTheSameTimeWhateverHoldsTheFactoryUp(Holdup holdup)
    {
        MatchDefinitions crewed = TestCrews.Definitions();
        DefinitionId other = new("test_bloomery_other");
        EntityId factory;
        Match match = holdup == Holdup.NoCrew
            ? TestCrews.OnFlatGround(
                TestCrews.Bloomery, out factory, definitions: crewed.With(recipes: [.. crewed.Recipes, crewed.RecipesOf(TestCrews.Bloomery)[0] with { Id = other }]))
            : OnFlatGround(ShippedGoods.Of(wood: 9, ore: 9), out factory);
        TestMatches.RunTicks(match, 5);
        HoldUp();

        Assert.True(Switch(match, factory, holdup == Holdup.NoCrew ? other : Rich).Succeeded);
        long ready = match.Tick + SwitchTicks;
        TestMatches.RunTicks(match, SwitchTicks / 2);
        HoldUp(); // Which may take a few ticks.
        TestMatches.RunTicks(match, (int)(ready - match.Tick) - 4);
        Assert.True(CycleOf(match, factory).IsSwitching);
        Assert.False(CycleOf(match, factory).IsProducing);
        TestMatches.RunTicks(match, 8);

        AutomaticFactoryState cycle = CycleOf(match, factory);
        Assert.False(cycle.IsSwitching);
        Assert.Equal(holdup == Holdup.Paused, cycle.IsPaused);
        Assert.Equal(holdup == Holdup.NoCrew, cycle.Block == ProductionBlock.NoCrew);
        Assert.Equal(holdup == Holdup.UnderAttack, cycle.IsProducing);
        if (holdup == Holdup.Paused)
        {
            TestOrders.OnBuilding(match, MatchOrderKind.PauseAutomaticFactory, factory, 0);
            Assert.True(CycleOf(match, factory).IsProducing);
        }

        void HoldUp()
        {
            if (holdup == Holdup.Paused)
            {
                TestOrders.OnBuilding(match, MatchOrderKind.PauseAutomaticFactory, factory, 0);
                TestOrders.OnBuilding(match, MatchOrderKind.PauseAutomaticFactory, factory, 1);
            }
            else if (holdup == Holdup.UnderAttack)
            {
                TestDamage.Deal(match, factory, 10, from: WorksSpot + new Vector3(0f, 0f, -5f));
            }
        }
    }

    public enum Holdup
    {
        Paused,
        NoCrew,
        UnderAttack,
    }

    /// <summary>The first recipe burns what is gathered slowly here, or not at all; the second needs only what is gathered at full speed.</summary>
    [Theory]
    [InlineData(1f, "test_rich")]
    [InlineData(0.5f, "test_plain")]
    [InlineData(null, "test_plain")]
    public void ANewFactoryStartsWithTheFirstRecipeWhoseRawResourcesAreGatheredAtFullSpeed(float? woodSpeed, string expected)
    {
        MatchDefinitions from = TestRecipes.Definitions();
        RawResourceRules ore = new() { Good = ShippedGoods.Ore, Deposits = new DepositCountRange(1, 1), ClusterRadius = 1f };
        ValueList<RawResourceRules> raw = woodSpeed is float speed ? [ore, ore with { Good = ShippedGoods.Wood, GatherSpeed = speed }] : [ore];
        Match match = TestMatches.OnFlatGround(definitions: from.With(
            recipes: [from.Recipes.Single(recipe => recipe.Id == Rich), .. from.Recipes.Where(recipe => recipe.Id != Rich)],
            environments: [TestMatches.Forest with { RawResources = raw }]));

        Assert.Equal(new DefinitionId(expected), CycleOf(match, match.AddBuilding(SideId.Cyan, Works, WorksSpot)).Recipe);
    }

    [Fact]
    public void ASwitchIsRefusedForARecipeTheBuildingDoesNotHaveOrCannotRunThere()
    {
        Match match = OnFlatGround(ShippedGoods.Of(ore: 9), out EntityId works);
        EntityId robots = match.AddBuilding(SideId.Cyan, TestMatches.RobotFactory, new Vector3(-6f, 0f, -6f));
        EntityId site = match.AddBuilding(SideId.Cyan, Works, new Vector3(-6f, 0f, 6f), underConstruction: true);

        Assert.Equal(OrderRejection.RecipeNotRunHere, Switch(match, works, TestMatches.MetalFactory).Rejection);
        Assert.Equal(OrderRejection.RecipeNotRunHere, Switch(match, works, new DefinitionId("gone")).Rejection);
        Assert.Equal(OrderRejection.RecipeNotRunHere, TestOrders.OnBuilding(match, MatchOrderKind.SwitchRecipe, works).Rejection);
        Assert.Equal(OrderRejection.NotAFactory, Switch(match, robots, Rich).Rejection);
        Assert.Equal(OrderRejection.NotOperational, Switch(match, site, Rich).Rejection);
        Assert.Equal(OrderRejection.RecipeNeedsDeposit, Switch(match, works, OnCrystal).Rejection);
        Assert.Equal(Plain, CycleOf(match, works).Recipe);
        Assert.True(CycleOf(match, works).IsProducing);
    }

    [Fact]
    public void ARecipeForADepositRunsOnlyOnADepositOfThatGood()
    {
        Match match = TestMatches.OnFlatGround(definitions: TestRecipes.Definitions());
        match.AddDeposit(ShippedGoods.Wood, WorksSpot, 100);
        match.AddDeposit(ShippedGoods.Crystal, -WorksSpot, 100);
        EntityId onWood = match.AddBuilding(SideId.Cyan, Works, WorksSpot);
        EntityId onCrystal = match.AddBuilding(SideId.Cyan, Works, -WorksSpot);

        Assert.Equal(OrderRejection.RecipeNeedsDeposit, Switch(match, onWood, OnCrystal).Rejection);
        Assert.Equal(OnCrystal, CycleOf(match, onCrystal).Recipe);
        Assert.True(Switch(match, onCrystal, Plain).Succeeded);
        Assert.True(Switch(match, onCrystal, OnCrystal).Succeeded);
    }

    [Fact]
    public void AnEnemyWhoSeesTheFactorySeesWhatItSwitchesToUntilItIsDone()
    {
        Match match = OnFlatGround(ShippedGoods.Of(wood: 9, ore: 9), out EntityId works, fogOfWar: true);
        match.SpawnUnit(SideId.Orange, TestMatches.Worker, WorksSpot + new Vector3(4f, 0f, 0f));
        match.Fog.Refresh();
        Assert.Null(SeenByOrange(match, works).Switching);

        Switch(match, works, Rich);

        BuildingView seen = SeenByOrange(match, works);
        Assert.Null(seen.Detail);
        Assert.Equal(new RecipeSwitchView(Rich, CycleOf(match, works).SwitchSecondsLeft), seen.Switching);
        TestMatches.RunTicks(match, SwitchTicks);
        Assert.Null(SeenByOrange(match, works).Switching);
    }

    [Fact]
    public void AKeyframeTakenDuringASwitchGoesOnTheSameWay()
    {
        Match match = OnFlatGround(ShippedGoods.Of(wood: 9, ore: 9), out EntityId works);
        TestMatches.RunTicks(match, 20);
        Switch(match, works, Rich);
        TestMatches.RunTicks(match, SwitchTicks / 2);
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        List<ulong> uninterrupted = HashesToTheFirstBatch(match);

        Match fresh = OnFlatGround(default, out _);
        fresh.RestoreKeyframe(keyframe);

        Assert.Equal(uninterrupted, HashesToTheFirstBatch(fresh));
        Assert.True(Goods(fresh)[ShippedGoods.Crystal] > 0);
    }

    [Fact]
    public void AReplaySwitchesTheRecipeAgain()
    {
        Match match = OnFlatGround(ShippedGoods.Of(wood: 9, ore: 9), out EntityId works);
        MatchRunner runner = new(match, []);
        runner.Run(10);
        match.Submit(SideId.Cyan, MatchOrder.SwitchRecipe(SideId.Cyan, works, Rich));
        runner.Run(SwitchTicks + Ticks(7f));
        runner.Recorder!.RecordFinalHash();
        ReplayHeader header = new(SimulationVersion.Current, MapGenerator.Version, "test", 0, [], match.Tick, false, null, MatchEndReason.None);
        Replay replay = ReplayCodec.Decode(ReplayCodec.Encode(runner.Recorder.Finish(header)));

        Match again = OnFlatGround(ShippedGoods.Of(wood: 9, ore: 9), out _);
        ReplayPlayback playback = new(replay, again);
        playback.PlayToEnd();

        Assert.False(playback.IsOutOfSync);
        Assert.Equal(Rich, CycleOf(again, works).Recipe);
        Assert.Equal(Goods(match), Goods(again));
    }

    private static List<ulong> HashesToTheFirstBatch(Match match)
    {
        List<ulong> hashes = [];
        for (int i = 0; i < SwitchTicks + Ticks(6f); i++)
        {
            TestMatches.RunTicks(match, 1);
            hashes.Add(match.ComputeStateHash());
        }

        return hashes;
    }

    /// <summary>The factory in Orange's view as it arrives at a Guest.</summary>
    private static BuildingView SeenByOrange(Match match, EntityId factory)
    {
        using PacketWriter writer = new();
        MatchViewCodec.Write(writer, Observer.Observe(match, Viewer.Of(SideId.Orange)));
        using PacketReader reader = new(writer.ToArray());
        return MatchViewCodec.Read(reader).Buildings.Single(building => building.Id == factory);
    }
}
