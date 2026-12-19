using NexusClash.Simulation;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Match;
using NexusClash.Systems.Construction;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Matches;

namespace NexusClash.Tests.Systems.Construction;

/// <summary>Deconstruct and Demolish Orders on a Side's own buildings and Construction sites.</summary>
[TestSuite]
public sealed class DeconstructTests
{
    private static int TicksFor(float seconds) => Mathf.CeilToInt(seconds * TickRate.TicksPerSecond);

    private static Building CreateOperationalBuilding(ArenaBuildResult arena, SideId side, BuildingType type, Vector3 near)
    {
        MatchController match = arena.MatchController;
        Vector3 pos = OpenGround.Near(match, near, 8f);
        Building building = ArenaBuilder.CreateBuildingNode(
            $"{type}Under Test", pos, side, type, arena.Config, (Node?)match.BuildingsContainer ?? match, startUnderConstruction: false);
        match.RegisterBuilding(building);
        return building;
    }

    private static async Task<(ISceneRunner Runner, Node3D Root, ArenaBuildResult Arena)> CreateArenaAsync()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "DeconstructTestScene" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
        arena.MatchController.InitializeMatch();
        arena.FogOfWar.ExploreWholeMap();
        arena.FogOfWar.ToggleFullMapReveal();
        return (runner, root, arena);
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task DeconstructingAMetalFactoryRefundsHalfItsCostAfterHalfItsConstructionTime()
    {
        (ISceneRunner runner, Node3D root, ArenaBuildResult arena) = await CreateArenaAsync();
        try
        {
            MatchController match = arena.MatchController;
            Building factory = CreateOperationalBuilding(arena, SideId.Cyan, BuildingType.MetalFactory, match.PlayerHq!.GlobalPosition + new Vector3(12f, 0f, 0f));
            match.SetGoods(SideId.Cyan, new GoodAmounts(0, 0));

            // The Metal Factory costs 40 Wood and 25 Ore and takes 12 s to build.
            bool accepted = BuildingRemovalService.TryDeconstruct(factory, match, out string reason);
            AssertThat(reason).IsEmpty();
            AssertThat(accepted).IsTrue();
            match.RunTicks(1);
            AssertThat(factory.IsDeconstructing).IsTrue();
            AssertThat(factory.IsOperational).IsFalse();

            match.RunTicks(TicksFor(5.5f));
            AssertThat(GodotObject.IsInstanceValid(factory) && factory.IsInsideTree()).IsTrue();
            AssertThat(match.GoodsOf(SideId.Cyan).Wood).IsEqual(0);

            match.RunTicks(TicksFor(1f));
            await runner.SimulateFrames(1);
            AssertThat(match.GetBuildings(SideId.Cyan)).NotContains(factory);
            AssertThat(match.GoodsOf(SideId.Cyan).Wood).IsEqual(20);
            AssertThat(match.GoodsOf(SideId.Cyan).Ore).IsEqual(12);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task CancellingADeconstructPartwayRestoresAWorkingBuildingAndRefundsNothing()
    {
        (ISceneRunner _, Node3D root, ArenaBuildResult arena) = await CreateArenaAsync();
        try
        {
            MatchController match = arena.MatchController;
            Building factory = CreateOperationalBuilding(arena, SideId.Cyan, BuildingType.MetalFactory, match.PlayerHq!.GlobalPosition + new Vector3(12f, 0f, 0f));
            match.SetGoods(SideId.Cyan, new GoodAmounts(0, 0));

            AssertThat(BuildingRemovalService.TryDeconstruct(factory, match, out _)).IsTrue();
            match.RunTicks(TicksFor(3f));
            AssertThat(BuildingRemovalService.TryCancelDeconstruct(factory, match, out string reason)).IsTrue();
            AssertThat(reason).IsEmpty();
            match.RunTicks(1);
            AssertThat(factory.IsDeconstructing).IsFalse();
            AssertThat(factory.IsOperational).IsTrue();

            match.RunTicks(TicksFor(10f));
            AssertThat(match.GetBuildings(SideId.Cyan)).Contains(factory);
            AssertThat(factory.IsOperational).IsTrue();
            AssertThat(match.GoodsOf(SideId.Cyan).Wood).IsEqual(0);
            AssertThat(match.GoodsOf(SideId.Cyan).Ore).IsEqual(0);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task AJustPlacedSiteIsRemovedAtOnceWithItsFullCostBack()
    {
        (ISceneRunner _, Node3D root, ArenaBuildResult arena) = await CreateArenaAsync();
        try
        {
            MatchController match = arena.MatchController;
            match.SetGoods(SideId.Cyan, new GoodAmounts(100, 100));
            Vector3 spot = OpenGround.Near(match, match.PlayerHq!.GlobalPosition + new Vector3(12f, 0f, 0f), 8f);
            Building site = VerifierPlacement.PlaceNear(match, SideId.Cyan, BuildingType.MetalFactory, spot, "site", 12f);
            AssertThat(site.IsUnderConstruction).IsTrue();
            AssertThat(match.GoodsOf(SideId.Cyan).Wood).IsEqual(60);

            AssertThat(BuildingRemovalService.TryDeconstruct(site, match, out string reason)).IsTrue();
            AssertThat(reason).IsEmpty();
            match.RunTicks(1);
            AssertThat(match.GetBuildings(SideId.Cyan)).NotContains(site);
            AssertThat(site.IsAlive).IsFalse();
            AssertThat(match.GoodsOf(SideId.Cyan).Wood).IsEqual(100);
            AssertThat(match.GoodsOf(SideId.Cyan).Ore).IsEqual(100);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task DemolishIsRefusedOnTheHqAndUnderAttackAndWorksOtherwise()
    {
        (ISceneRunner _, Node3D root, ArenaBuildResult arena) = await CreateArenaAsync();
        try
        {
            MatchController match = arena.MatchController;
            Building hq = match.PlayerHq!;
            Building turret = CreateOperationalBuilding(arena, SideId.Cyan, BuildingType.Turret, hq.GlobalPosition + new Vector3(12f, 0f, 0f));
            match.SetGoods(SideId.Cyan, new GoodAmounts(0, 0));

            AssertThat(BuildingRemovalService.TryDemolish(hq, match, out string hqReason)).IsFalse();
            AssertThat(hqReason).IsEqual(BuildingRemovalService.CannotDemolishHqReason);
            AssertThat(hq.IsAlive).IsTrue();

            MatchStaging.Damage(turret, 1);
            AssertThat(BuildingRemovalService.TryDemolish(turret, match, out string attackReason)).IsFalse();
            AssertThat(attackReason).Contains("Under attack");
            AssertThat(turret.IsAlive).IsTrue();

            match.RunTicks(TicksFor(5.1f));
            AssertThat(BuildingRemovalService.TryDemolish(turret, match, out string reason)).IsTrue();
            AssertThat(reason).IsEmpty();
            match.RunTicks(1);
            AssertThat(turret.IsAlive).IsFalse();
            AssertThat(match.GetBuildings(SideId.Cyan)).NotContains(turret);
            AssertThat(match.GoodsOf(SideId.Cyan).Wood).IsEqual(0);
            AssertThat(match.GoodsOf(SideId.Cyan).Ore).IsEqual(0);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task ADeconstructPausesUnderFireAndFinishesAfterTheUnderAttackWindow()
    {
        (ISceneRunner _, Node3D root, ArenaBuildResult arena) = await CreateArenaAsync();
        try
        {
            MatchController match = arena.MatchController;
            Building factory = CreateOperationalBuilding(arena, SideId.Cyan, BuildingType.MetalFactory, match.PlayerHq!.GlobalPosition + new Vector3(12f, 0f, 0f));
            match.SetGoods(SideId.Cyan, new GoodAmounts(0, 0));

            MatchStaging.Damage(factory, 1);
            AssertThat(BuildingRemovalService.TryDeconstruct(factory, match, out string refused)).IsFalse();
            AssertThat(refused).Contains("Under attack");
            match.RunTicks(TicksFor(5.1f));

            AssertThat(BuildingRemovalService.TryDeconstruct(factory, match, out _)).IsTrue();
            match.RunTicks(TicksFor(3f));
            float progressWhenHit = factory.DeconstructProgress;
            MatchStaging.Damage(factory, 1);
            AssertThat(factory.IsDeconstructPaused).IsTrue();

            // 3 s of work remain; under fire for 5 s, so 7 s later it is still standing.
            match.RunTicks(TicksFor(4.9f));
            AssertThat(factory.DeconstructProgress).IsEqual(progressWhenHit);
            match.RunTicks(TicksFor(2f));
            AssertThat(match.GetBuildings(SideId.Cyan)).Contains(factory);
            AssertThat(match.GoodsOf(SideId.Cyan).Wood).IsEqual(0);

            match.RunTicks(TicksFor(1.5f));
            AssertThat(match.GetBuildings(SideId.Cyan)).NotContains(factory);
            AssertThat(match.GoodsOf(SideId.Cyan).Wood).IsEqual(20);
            AssertThat(match.GoodsOf(SideId.Cyan).Ore).IsEqual(12);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task TheOnlyHqCanNotBeDeconstructedAndItsRemovalDoesNotDefeatTheSide()
    {
        (ISceneRunner _, Node3D root, ArenaBuildResult arena) = await CreateArenaAsync();
        try
        {
            MatchController match = arena.MatchController;
            Building hq = match.PlayerHq!;

            AssertThat(BuildingRemovalService.TryDeconstruct(hq, match, out string reason)).IsFalse();
            AssertThat(reason).IsEqual(BuildingRemovalService.HqNeedsAnotherHqReason);
            AssertThat(hq.IsDeconstructing).IsFalse();
            AssertThat(hq.IsOperational).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task DeconstructOrdersAreRecordedAndARestoredKeyframeReplaysThemExactly()
    {
        (ISceneRunner runner, Node3D root, ArenaBuildResult arena) = await CreateArenaAsync();
        try
        {
            MatchController match = arena.MatchController;
            Building factory = CreateOperationalBuilding(arena, SideId.Cyan, BuildingType.MetalFactory, match.PlayerHq!.GlobalPosition + new Vector3(12f, 0f, 0f));
            System.Collections.Generic.List<MatchOrder> recorded = new();
            match.OrderRecorded += order => recorded.Add(order.Order);

            AssertThat(BuildingRemovalService.TryDeconstruct(factory, match, out _)).IsTrue();
            AssertThat(BuildingRemovalService.TryDemolish(match.PlayerHq, match, out _)).IsFalse();
            match.RunTicks(1);
            // The refused Demolish changed nothing, so it is not recorded.
            AssertThat(recorded.Count).IsEqual(1);
            AssertThat(recorded[0].Kind).IsEqual(MatchOrderKind.Deconstruct);
            AssertThat(recorded[0].Target).IsEqual(factory.Id.Value);

            match.RunTicks(TicksFor(2f));
            MatchStaging.Damage(factory, 1);
            match.RunTicks(TicksFor(1f));
            SimulationKeyframe keyframe = match.CaptureKeyframe();
            ulong hashAtKeyframe = match.ComputeStateHash();
            match.RunTicks(TicksFor(10f));
            ulong hashAfter = match.ComputeStateHash();
            AssertThat(match.GetBuildings(SideId.Cyan)).NotContains(factory);

            // Let the removed building be freed, as a frame does between ticks in a real match.
            await runner.SimulateFrames(1);
            match.RestoreKeyframe(keyframe);
            AssertThat(match.ComputeStateHash()).IsEqual(hashAtKeyframe);
            match.RunTicks(TicksFor(10f));
            AssertThat(match.ComputeStateHash()).IsEqual(hashAfter);

            Building turret = CreateOperationalBuilding(arena, SideId.Cyan, BuildingType.Turret, match.PlayerHq.GlobalPosition + new Vector3(-12f, 0f, 0f));
            match.Submit(MatchOrders.ForBuilding(MatchOrderKind.Deconstruct, turret, 0));
            match.RunTicks(1);
            AssertThat(turret.IsDeconstructing).IsTrue();
            match.Submit(MatchOrders.ForBuilding(MatchOrderKind.CancelDeconstruct, turret, 0));
            match.RunTicks(1);
            AssertThat(turret.IsDeconstructing).IsFalse();
            match.Submit(MatchOrders.ForBuilding(MatchOrderKind.Demolish, turret, 0));
            match.RunTicks(1);
            AssertThat(turret.IsAlive).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task WhatDependsOnADeconstructedBuildingLetsGo()
    {
        (ISceneRunner runner, Node3D root, ArenaBuildResult arena) = await CreateArenaAsync();
        try
        {
            MatchController match = arena.MatchController;
            Vector3 hqPos = match.PlayerHq!.GlobalPosition;
            Building station = CreateOperationalBuilding(arena, SideId.Cyan, BuildingType.WoodStation, hqPos + new Vector3(-12f, 0f, 0f));
            Robot worker = match.GetRobots(SideId.Cyan)[0];
            RobotCommandService.IssueAssignWorkerOrder(new[] { worker }, station);
            AssertThat(TestTicks.ApplyOrders(match).Applied).IsTrue();
            AssertThat(worker.Worker!.AssignedStation).IsEqual(station);

            Building factory = CreateOperationalBuilding(arena, SideId.Cyan, BuildingType.RobotFactory, hqPos + new Vector3(12f, 0f, 0f));
            match.SetGoods(SideId.Cyan, new GoodAmounts(500, 500, 500, 500, 500));
            AssertThat(factory.RobotFactory!.EnqueueRobot(RobotType.Worker, match)).IsTrue();
            AssertThat(factory.RobotFactory.EnqueueRobot(RobotType.Worker, match)).IsTrue();
            match.RunTicks(1);
            AssertThat(factory.RobotFactory.HasActiveBuild).IsTrue();
            AssertThat(match.GetSide(SideId.Cyan).ReservedRobotSlots).IsGreater(0);

            AssertThat(BuildingRemovalService.TryDeconstruct(station, match, out _)).IsTrue();
            AssertThat(BuildingRemovalService.TryDeconstruct(factory, match, out _)).IsTrue();
            match.RunTicks(TicksFor(30f));
            await runner.SimulateFrames(1);

            AssertThat(match.GetBuildings(SideId.Cyan)).NotContains(station);
            AssertThat(match.GetBuildings(SideId.Cyan)).NotContains(factory);
            AssertThat(worker.Worker.AssignedStation).IsNull();
            AssertThat(worker.Worker.State).IsEqual(WorkerState.Idle);
            AssertThat(match.GetSide(SideId.Cyan).ReservedRobotSlots).IsEqual(0);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }
}
