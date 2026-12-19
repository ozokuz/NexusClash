using NexusClash.Simulation;
using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Match;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Orders;

namespace NexusClash.Tests.Systems.Orders;

/// <summary>
/// Attack-move (#135): Combat robots fight visible enemies in weapon range by priority on the way to
/// the point, then carry on to it; Workers only move; an empty Magazine stops the robot.
/// </summary>
[TestSuite]
public sealed class AttackMoveTests
{
    private const int MaxTicks = TickRate.TicksPerSecond * 40;

    [TestCase]
    [RequireGodotRuntime]
    public async Task AttackMoveDestroysEnemiesByPriorityThenReachesThePoint()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AttackMoveScene" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);

        try
        {
            MatchController match = StageMatch(arena);
            Vector3 basePos = OpenGround.Near(match, new Vector3(-20f, 0f, -20f), 14f);
            match.SetGoods(SideId.Orange, new GoodAmounts(0, 0));

            Robot attacker = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, basePos);
            MatchStaging.SetAmmo(attacker, attacker.MagazineCapacity);
            Robot worker = match.SpawnRobot(SideId.Cyan, RobotType.Worker, basePos + new Vector3(-1.5f, 0f, 0f));

            // All four within weapon range at once, the lowest priority nearest: only priority decides the order.
            Building station = CreateOperationalBuilding(arena, match, "OrangeStation", BuildingType.WoodStation, basePos + new Vector3(0f, 0f, 4.5f));
            Robot enemyWorker = match.SpawnRobot(SideId.Orange, RobotType.Worker, basePos + new Vector3(3f, 0f, 0f));
            Building turret = CreateOperationalBuilding(arena, match, "OrangeTurret", BuildingType.Turret, basePos + new Vector3(0f, 0f, -5f));
            Robot enemyCombat = match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, basePos + new Vector3(5.5f, 0f, 1f));

            List<SideEntity> deaths = new();
            foreach (SideEntity enemy in new SideEntity[] { station, enemyWorker, turret, enemyCombat })
            {
                MatchStaging.Damage(enemy, enemy.CurrentHp - 1);
                enemy.Died += deaths.Add;
            }

            arena.FogOfWar.RefreshVisibility();

            Vector3 point = basePos + new Vector3(-12f, 0f, 0f);
            MoveOrderResult result = RobotCommandService.IssueAttackMoveOrder(new[] { attacker, worker }, point);
            match.RunTicks(1);
            AssertThat(result.AcceptedCount).IsEqual(2);
            AssertThat(attacker.Combat!.State).IsEqual(CombatRobotState.AttackMoving);

            bool workerAttacked = false;
            for (int tick = 0; tick < MaxTicks && !(deaths.Count == 4 && attacker.Combat.State == CombatRobotState.Idle && !worker.Mover!.IsMoving); tick++)
            {
                match.RunTicks(1);
                workerAttacked |= worker.Worker!.State == WorkerState.Attacking;
            }

            AssertThat(deaths).ContainsExactly(enemyCombat, turret, enemyWorker, station);
            AssertThat(IsNear(attacker, point)).IsTrue();
            AssertThat(IsNear(worker, point)).IsTrue();
            AssertThat(workerAttacked).IsFalse();
            AssertThat(worker.CurrentHp).IsEqual(worker.MaxHp);
            AssertThat(attacker.Combat.State).IsEqual(CombatRobotState.Idle);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task CombatRobotWithoutAutoRearmStopsWhenItsMagazineEmpties()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AttackMoveEmptyScene" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);

        try
        {
            MatchController match = StageMatch(arena);
            Vector3 basePos = OpenGround.Near(match, new Vector3(-20f, 0f, -20f), 14f);
            match.SetGoods(SideId.Cyan, new GoodAmounts(0, 0, ammo: 100));
            Building factory = ArenaBuilder.CreateBuildingNode(
                "CyanMunitions", basePos + new Vector3(-6f, 0f, 6f), SideId.Cyan, BuildingType.MunitionsFactory,
                arena.Config, arena.BuildingsRoot, startUnderConstruction: false);
            match.RegisterBuilding(factory);

            Robot attacker = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, basePos);
            MatchStaging.SetAmmo(attacker, 2);
            Building station = CreateOperationalBuilding(arena, match, "OrangeStation", BuildingType.WoodStation, basePos + new Vector3(8f, 0f, 3f));
            arena.FogOfWar.RefreshVisibility();

            Vector3 point = basePos + new Vector3(12f, 0f, 0f);
            AssertThat(RobotCommandService.IssueAttackMoveOrder(new[] { attacker }, point).AllAccepted).IsTrue();

            bool wentToRearm = false;
            for (int tick = 0; tick < MaxTicks && attacker.CurrentAmmo > 0; tick++)
            {
                match.RunTicks(1);
            }

            for (int tick = 0; tick < TickRate.TicksPerSecond * 5; tick++)
            {
                match.RunTicks(1);
                wentToRearm |= attacker.Combat!.State is CombatRobotState.Rearming or CombatRobotState.WaitingForAmmo;
            }

            AssertThat(attacker.CurrentAmmo).IsEqual(0);
            AssertThat(station.CurrentHp).IsEqual(station.MaxHp - 2 * attacker.Combat!.DamagePerShot);
            AssertThat(wentToRearm).IsFalse();
            AssertThat(attacker.Combat.State).IsEqual(CombatRobotState.Idle);
            AssertThat(attacker.Mover!.IsMoving).IsFalse();
            AssertThat(IsNear(attacker, point)).IsFalse();
            AssertThat(attacker.Combat.LastStatusNote).IsEqual(CombatRobotLogic.MagazineEmptyNote);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task AttackMoveIsRecordedAndReappliesFromTheRecord()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AttackMoveRecordScene" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);

        try
        {
            MatchController match = StageMatch(arena);
            Vector3 basePos = OpenGround.Near(match, new Vector3(-20f, 0f, -20f), 14f);
            Robot attacker = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, basePos);
            List<MatchOrder> recorded = new();
            match.OrderRecorded += order => recorded.Add(order.Order);

            Vector3 point = basePos + new Vector3(10f, 0f, 0f);
            RobotCommandService.IssueAttackMoveOrder(new[] { attacker }, point);
            match.RunTicks(1);

            AssertThat(recorded.Count).IsEqual(1);
            MatchOrder attackMove = recorded[0];
            AssertThat(attackMove.Kind).IsEqual(MatchOrderKind.AttackMove);
            AssertThat(attackMove.Point.ToGodot()).IsEqual(point);
            AssertThat(attackMove.Robots).ContainsExactly(attacker.Id.Value);

            RobotCommandService.IssueMoveOrder(attacker, basePos + new Vector3(-8f, 0f, 0f));
            match.RunTicks(1);
            AssertThat(attacker.Combat!.State).IsEqual(CombatRobotState.Moving);

            match.Submit(attackMove);
            match.RunTicks(1);
            AssertThat(attacker.Combat.State).IsEqual(CombatRobotState.AttackMoving);
            AssertThat(attacker.ActivityLabel).IsEqual("Attack-moving");
            AssertThat(attacker.Mover!.CurrentDestination.DistanceTo(point)).IsLess(1f);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task AQueuedAttackMoveStartsWhenTheCurrentOrderIsDone()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AttackMoveQueueScene" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);

        try
        {
            MatchController match = StageMatch(arena);
            Vector3 basePos = OpenGround.Near(match, new Vector3(-20f, 0f, -20f), 14f);
            Robot attacker = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, basePos);
            Vector3 first = basePos + new Vector3(4f, 0f, 0f);
            Vector3 point = basePos + new Vector3(4f, 0f, 8f);

            RobotCommandService.IssueMoveOrder(attacker, first);
            AssertThat(TestTicks.ApplyOrders(match).Succeeded).IsTrue();
            RobotCommandService.EnqueueOrder(new[] { attacker }, MatchOrderKind.AttackMove, null, point, match);
            AssertThat(TestTicks.ApplyOrders(match).Succeeded).IsTrue();
            AssertThat(attacker.OrderQueue.Count).IsEqual(1);
            AssertThat(attacker.Combat!.State).IsEqual(CombatRobotState.Moving);

            for (int tick = 0; tick < MaxTicks && attacker.Combat.State != CombatRobotState.AttackMoving; tick++)
            {
                match.RunTicks(1);
            }

            AssertThat(attacker.Combat.State).IsEqual(CombatRobotState.AttackMoving);
            AssertThat(attacker.OrderQueue.Count).IsEqual(0);
            AssertThat(Flat(attacker.Combat.AttackMovePoint - point)).IsLess(1f);

            // A plain Attack-move replaces the current Order and clears the queue.
            RobotCommandService.EnqueueOrder(new[] { attacker }, MatchOrderKind.Move, null, first, match);
            AssertThat(TestTicks.ApplyOrders(match).Succeeded).IsTrue();
            AssertThat(attacker.OrderQueue.Count).IsEqual(1);
            RobotCommandService.IssueAttackMoveOrder(new[] { attacker }, basePos);
            AssertThat(TestTicks.ApplyOrders(match).Succeeded).IsTrue();
            AssertThat(attacker.OrderQueue.Count).IsEqual(0);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    private static float Flat(Vector3 offset) => new Vector2(offset.X, offset.Z).Length();

    private static MatchController StageMatch(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        match.InitializeMatch();
        match.SetBotEnabled(false);
        arena.FogOfWar.ExploreWholeMap();
        arena.FogOfWar.ToggleFullMapReveal();
        return match;
    }

    private static Building CreateOperationalBuilding(ArenaBuildResult arena, MatchController match, string name, BuildingType type, Vector3 position)
    {
        Building building = ArenaBuilder.CreateBuildingNode(name, position, SideId.Orange, type, arena.Config, arena.BuildingsRoot, startUnderConstruction: false);
        match.RegisterBuilding(building);
        return building;
    }

    private static bool IsNear(Robot robot, Vector3 point)
    {
        Vector3 offset = robot.GlobalPosition - point;
        return new Vector2(offset.X, offset.Z).Length() <= 2.5f;
    }
}
