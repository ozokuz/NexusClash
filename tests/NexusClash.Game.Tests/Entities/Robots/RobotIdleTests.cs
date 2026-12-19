using NexusClash.Simulation;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Match;
using NexusClash.Systems.Construction;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Entities.Robots;

/// <summary>
/// Idle: no Order, an empty Order queue, and not fighting, gathering, building, rearming or
/// recovering health at an HQ. A full-health Robot standing at the HQ is Idle.
/// </summary>
[TestSuite]
public sealed class RobotIdleTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task DamagedRobotHealingAtHqIsNotIdleUntilFullHealth()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "RobotIdleRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await StartMatchAsync(runner, root);
            MatchController match = arena.MatchController;
            Vector3 hqPos = match.PlayerHq!.GlobalPosition;
            Robot worker = match.SpawnRobot(SideId.Cyan, RobotType.Worker, new Vector3(hqPos.X + 6f, 0f, hqPos.Z));
            AssertThat(worker.IsIdle(match)).IsTrue();

            MatchStaging.Damage(worker, 10);
            AssertThat(worker.IsIdle(match)).IsFalse();

            // Recovery delay (5 s) plus 10 HP at 5 HP/s, with margin.
            match.RunTicks(TickRate.TicksPerSecond * 9);
            AssertThat(worker.IsDamaged).IsFalse();
            AssertThat(worker.IsIdle(match)).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task DamagedRobotAwayFromHqIsIdle()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "RobotIdleRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await StartMatchAsync(runner, root);
            MatchController match = arena.MatchController;
            Vector3 hqPos = match.PlayerHq!.GlobalPosition;
            Robot worker = match.SpawnRobot(SideId.Cyan, RobotType.Worker, new Vector3(hqPos.X + 20f, 0f, hqPos.Z + 20f));
            MatchStaging.Damage(worker, 10);

            AssertThat(worker.IsIdle(match)).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task RobotWithMoveOrderIsNotIdle()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "RobotIdleRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await StartMatchAsync(runner, root);
            MatchController match = arena.MatchController;
            Vector3 hqPos = match.PlayerHq!.GlobalPosition;
            Robot combat = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, new Vector3(hqPos.X + 8f, 0f, hqPos.Z + 8f));
            AssertThat(combat.IsIdle(match)).IsTrue();

            RobotCommandService.IssueMoveOrder(new[] { combat }, new Vector3(hqPos.X + 20f, 0f, hqPos.Z + 20f));
            match.RunTicks(1);
            AssertThat(combat.IsIdle(match)).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task WorkerWhoseStationIsGoneBecomesIdle()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "RobotIdleRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await StartMatchAsync(runner, root);
            MatchController match = arena.MatchController;
            Robot worker = match.GetRobots(SideId.Cyan)[0];
            Building station = PlaceStationNear(arena, worker.GlobalPosition + new Vector3(6f, 0f, 6f));

            AssertThat(RobotCommandService.IssueAssignWorkerOrder(worker, station).AcceptedCount).IsEqual(1);
            match.RunTicks(5);
            AssertThat(worker.IsIdle(match)).IsFalse();

            MatchStaging.Destroy(station);
            match.RunTicks(2);
            AssertThat(worker.IsIdle(match)).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task WorkerWhoseStationIsDeconstructedBecomesIdle()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "RobotIdleRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await StartMatchAsync(runner, root);
            MatchController match = arena.MatchController;
            Robot worker = match.GetRobots(SideId.Cyan)[0];
            Building station = PlaceStationNear(arena, worker.GlobalPosition + new Vector3(6f, 0f, 6f));

            AssertThat(RobotCommandService.IssueAssignWorkerOrder(worker, station).AcceptedCount).IsEqual(1);
            match.RunTicks(5);
            AssertThat(worker.IsIdle(match)).IsFalse();

            AssertThat(BuildingRemovalService.TryDeconstruct(station, match, out string reason)).IsTrue();
            match.RunTicks(1);
            AssertThat(reason).IsEmpty();
            for (int tick = 0; tick < TickRate.TicksPerSecond * 30 && match.GetBuildings(SideId.Cyan).Contains(station); tick++)
            {
                match.RunTicks(1);
            }

            AssertThat(match.GetBuildings(SideId.Cyan)).NotContains(station);
            match.RunTicks(2);
            AssertThat(worker.IsIdle(match)).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task WorkerKeepsItsStationWhileItIsDeconstructingAndAfterTheDeconstructIsCancelled()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "RobotIdleRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await StartMatchAsync(runner, root);
            MatchController match = arena.MatchController;
            Robot worker = match.GetRobots(SideId.Cyan)[0];
            Building station = PlaceStationNear(arena, worker.GlobalPosition + new Vector3(6f, 0f, 6f));

            AssertThat(RobotCommandService.IssueAssignWorkerOrder(worker, station).AcceptedCount).IsEqual(1);
            match.RunTicks(5);

            AssertThat(BuildingRemovalService.TryDeconstruct(station, match, out _)).IsTrue();
            match.RunTicks(TickRate.TicksPerSecond);
            AssertThat(station.IsDeconstructing).IsTrue();
            AssertThat(worker.Worker!.AssignedStation).IsSame(station);
            AssertThat(worker.IsIdle(match)).IsFalse();

            AssertThat(BuildingRemovalService.TryCancelDeconstruct(station, match, out _)).IsTrue();
            match.RunTicks(TickRate.TicksPerSecond);
            AssertThat(worker.Worker.AssignedStation).IsSame(station);
            AssertThat(worker.IsIdle(match)).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task AttackMovingCombatRobotIsNotIdleEvenWhileHaltedToFight()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "TestScene" });
        Node3D root = new() { Name = "RobotIdleRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await StartMatchAsync(runner, root);
            MatchController match = arena.MatchController;
            match.SetBotEnabled(false);
            Vector3 basePos = OpenGround.Near(match, new Vector3(-20f, 0f, -20f), 14f);
            Robot attacker = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, basePos);
            MatchStaging.SetAmmo(attacker, attacker.MagazineCapacity);
            match.SpawnRobot(SideId.Orange, RobotType.Worker, basePos + new Vector3(3f, 0f, 0f));
            arena.FogOfWar.RefreshVisibility();

            Vector3 point = basePos + new Vector3(-12f, 0f, 0f);
            AssertThat(RobotCommandService.IssueAttackMoveOrder(new[] { attacker }, point).AcceptedCount).IsEqual(1);
            match.RunTicks(1);
            AssertThat(attacker.IsIdle(match)).IsFalse();

            // The enemy Worker is in weapon range, so the robot stops walking to fight it.
            match.RunTicks(2);
            AssertThat(attacker.Combat!.State).IsEqual(CombatRobotState.AttackMoving);
            AssertThat(attacker.Mover!.IsMoving).IsFalse();
            AssertThat(attacker.IsIdle(match)).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    private static Building PlaceStationNear(ArenaBuildResult arena, Vector3 preferred)
    {
        MatchController match = arena.MatchController;
        Vector3 pos = preferred;
        if (MoveToTarget.TrySampleNavMesh(arena.MatchController.Pathfinder, preferred, 8f, out Vector3 snapped))
        {
            pos = new Vector3(snapped.X, 0f, snapped.Z);
        }

        Building station = ArenaBuilder.CreateBuildingNode(
            "IdleTestWoodStation", pos, SideId.Cyan, BuildingType.WoodStation, arena.Config, arena.BuildingsRoot,
            startUnderConstruction: false);
        match.RegisterBuilding(station);
        match.SyncNavigation();
        return station;
    }

    private static async Task<ArenaBuildResult> StartMatchAsync(ISceneRunner runner, Node3D root)
    {
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
        arena.MatchController.InitializeMatch();
        arena.FogOfWar.ExploreWholeMap();
        arena.FogOfWar.ToggleFullMapReveal();
        await runner.SimulateFrames(1);
        return arena;
    }
}
