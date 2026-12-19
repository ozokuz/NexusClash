using NexusClash.Simulation;
using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Match;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Ui.World;
using NexusClash.World;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Matches;

namespace NexusClash.Tests.Systems.Orders;

/// <summary>
/// Auto-rearm (#136): a Combat robot with Auto-rearm on goes to Rearm by itself when its Magazine runs
/// empty, then carries on with its Orders; with it off (the default) it stops and waits.
/// </summary>
[TestSuite]
public sealed class AutoRearmTests
{
    private const int MaxTicks = TickRate.TicksPerSecond * 60;

    [TestCase]
    [RequireGodotRuntime]
    public async Task WithAutoRearmOnARobotRearmsMidAttackMoveThenFinishesIt()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AutoRearmAttackMoveScene" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);

        try
        {
            MatchController match = StageMatch(arena);
            Vector3 basePos = OpenGround.Near(match, new Vector3(-20f, 0f, -20f), 14f);
            match.SetGoods(SideId.Cyan, new GoodAmounts(0, 0, ammo: 100));
            Building factory = CreateOperationalBuilding(arena, match, "CyanMunitions", SideId.Cyan, BuildingType.MunitionsFactory, basePos + new Vector3(-6f, 0f, 6f));

            Robot attacker = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, basePos);
            MatchStaging.SetAmmo(attacker, 2);
            AssertThat(attacker.Combat!.AutoRearm).IsFalse();
            RobotCommandService.IssueSetAutoRearmOrder(new[] { attacker }, true, match);
            AssertThat(TestTicks.ApplyOrders(match).Succeeded).IsTrue();
            AssertThat(attacker.Combat.AutoRearm).IsTrue();

            Building station = CreateOperationalBuilding(arena, match, "OrangeStation", SideId.Orange, BuildingType.WoodStation, basePos + new Vector3(8f, 0f, 3f));
            MatchStaging.Damage(station, station.CurrentHp - 4 * attacker.Combat.DamagePerShot);
            arena.FogOfWar.RefreshVisibility();

            Vector3 point = basePos + new Vector3(16f, 0f, 0f);
            AssertThat(RobotCommandService.IssueAttackMoveOrder(new[] { attacker }, point).AllAccepted).IsTrue();

            bool rearmed = false;
            bool stationDestroyed = false;
            station.Died += _ => stationDestroyed = true;
            for (int tick = 0; tick < MaxTicks && !(stationDestroyed && attacker.Combat.State == CombatRobotState.Idle && !attacker.Mover!.IsMoving); tick++)
            {
                match.RunTicks(1);
                rearmed |= attacker.Combat.State is CombatRobotState.Rearming or CombatRobotState.WaitingForAmmo;
            }

            AssertThat(rearmed).IsTrue();
            AssertThat(stationDestroyed).IsTrue();
            AssertThat(IsNear(attacker, point)).IsTrue();
            AssertThat(attacker.Combat.State).IsEqual(CombatRobotState.Idle);
            AssertThat(factory.IsAlive).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task AnAutoRearmingRobotShowsARearmPathMarkerThenItsAttackMove()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AutoRearmPathMarkerScene" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);

        try
        {
            MatchController match = StageMatch(arena);
            Vector3 basePos = OpenGround.Near(match, new Vector3(-20f, 0f, -20f), 14f);
            match.SetGoods(SideId.Cyan, new GoodAmounts(0, 0, ammo: 100));
            Building factory = CreateOperationalBuilding(arena, match, "CyanMunitions", SideId.Cyan, BuildingType.MunitionsFactory, basePos + new Vector3(-12f, 0f, 12f));

            Robot attacker = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, basePos);
            MatchStaging.SetAmmo(attacker, 1);
            AssertThat(RobotCommandService.IssueSetAutoRearmOrder(new[] { attacker }, true, match).AllAccepted).IsTrue();

            Building station = CreateOperationalBuilding(arena, match, "OrangeStation", SideId.Orange, BuildingType.WoodStation, basePos + new Vector3(8f, 0f, 3f));
            arena.FogOfWar.RefreshVisibility();

            Vector3 point = basePos + new Vector3(16f, 0f, 0f);
            AssertThat(RobotCommandService.IssueAttackMoveOrder(new[] { attacker }, point).AllAccepted).IsTrue();

            for (int tick = 0; tick < MaxTicks && attacker.Combat!.State != CombatRobotState.Rearming; tick++)
            {
                match.RunTicks(1);
            }

            AssertThat(attacker.Combat!.State).IsEqual(CombatRobotState.Rearming);
            var route = PathMarkerRoute.For(attacker);
            AssertThat(route.Markers.Count).IsGreaterEqual(2);
            AssertThat(route.Markers[0].Kind).IsEqual(PathMarkerKind.Rearm);
            AssertThat(route.Markers[0].Position.DistanceTo(factory.GlobalPosition)).IsLess(0.01f);
            AssertThat(route.Markers[1].Kind).IsEqual(PathMarkerKind.AttackMove);
            AssertThat(station.IsAlive).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task TheToggleIsARecordedOrderInTheStateHashAndKeyframes()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AutoRearmRecordScene" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);

        try
        {
            MatchController match = StageMatch(arena);
            Vector3 basePos = OpenGround.Near(match, new Vector3(-20f, 0f, -20f), 14f);
            Robot combat = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, basePos);
            Robot worker = match.SpawnRobot(SideId.Cyan, RobotType.Worker, basePos + new Vector3(2f, 0f, 0f));
            List<MatchOrder> recorded = new();
            match.OrderRecorded += order => recorded.Add(order.Order);

            SimulationKeyframe offFrame = match.CaptureKeyframe();
            ulong offHash = match.ComputeStateHash();

            RobotCommandService.IssueSetAutoRearmOrder(new[] { combat, worker }, true, match);
            OrderOutcome outcome = TestTicks.ApplyOrders(match);
            AssertThat(outcome.Accepted).IsEqual(1);
            AssertThat(outcome.Refused).IsEqual(1);
            AssertThat(combat.Combat!.AutoRearm).IsTrue();
            AssertThat(match.ComputeStateHash()).IsNotEqual(offHash);

            AssertThat(recorded.Count).IsEqual(1);
            MatchOrder toggle = recorded[0];
            AssertThat(toggle.Kind).IsEqual(MatchOrderKind.SetAutoRearm);
            AssertThat(toggle.Value).IsEqual(1);
            AssertThat(toggle.Robots).ContainsExactly(combat.Id.Value, worker.Id.Value);

            SimulationKeyframe onFrame = match.CaptureKeyframe();
            match.RestoreKeyframe(offFrame);
            AssertThat(combat.Combat.AutoRearm).IsFalse();
            AssertThat(match.ComputeStateHash()).IsEqual(offHash);

            match.Submit(toggle);
            match.RunTicks(1);
            AssertThat(combat.Combat.AutoRearm).IsTrue();
            match.Submit(toggle with { Value = 0 });
            match.RunTicks(1);
            AssertThat(combat.Combat.AutoRearm).IsFalse();
            match.RestoreKeyframe(onFrame);
            AssertThat(combat.Combat.AutoRearm).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task WithNoMunitionsFactoryAnAutoRearmRobotStopsAndDropsItsQueue()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AutoRearmNoFactoryScene" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);

        try
        {
            MatchController match = StageMatch(arena);
            Vector3 basePos = OpenGround.Near(match, new Vector3(-20f, 0f, -20f), 14f);
            Robot attacker = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, basePos);
            MatchStaging.SetAmmo(attacker, 1);
            RobotCommandService.IssueSetAutoRearmOrder(new[] { attacker }, true, match);
            CreateOperationalBuilding(arena, match, "OrangeStation", SideId.Orange, BuildingType.WoodStation, basePos + new Vector3(6f, 0f, 3f));
            arena.FogOfWar.RefreshVisibility();

            Vector3 point = basePos + new Vector3(14f, 0f, 0f);
            Vector3 after = basePos + new Vector3(0f, 0f, 10f);
            // The Move joins the queue behind the Attack-move in the same tick.
            AssertThat(RobotCommandService.IssueAttackMoveOrder(new[] { attacker }, point).AllAccepted).IsTrue();
            AssertThat(RobotCommandService.EnqueueOrder(new[] { attacker }, MatchOrderKind.Move, null, after, match).AllAccepted).IsTrue();

            for (int tick = 0; tick < MaxTicks && attacker.CurrentAmmo > 0; tick++)
            {
                match.RunTicks(1);
            }

            match.RunTicks(TickRate.TicksPerSecond * 3);

            AssertThat(attacker.CurrentAmmo).IsEqual(0);
            AssertThat(attacker.OrderQueue.Count).IsEqual(0);
            AssertThat(attacker.Combat!.State).IsEqual(CombatRobotState.Idle);
            AssertThat(attacker.Mover!.IsMoving).IsFalse();
            AssertThat(IsNear(attacker, point)).IsFalse();
            AssertThat(IsNear(attacker, after)).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task AnIdleRobotThatEmptiesItsMagazineRearmsOnlyWithAutoRearmOn()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "AutoRearmIdleScene" });
        var root = (Node3D)runner.Scene();
        ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);

        try
        {
            MatchController match = StageMatch(arena);
            Vector3 basePos = OpenGround.Near(match, new Vector3(-20f, 0f, -20f), 14f);
            match.SetGoods(SideId.Cyan, new GoodAmounts(0, 0, ammo: 100));
            CreateOperationalBuilding(arena, match, "CyanMunitions", SideId.Cyan, BuildingType.MunitionsFactory, basePos + new Vector3(-6f, 0f, 6f));
            Robot off = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, basePos);
            Robot on = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, basePos + new Vector3(0f, 0f, -2f));
            MatchStaging.SetAmmo(off, 1);
            MatchStaging.SetAmmo(on, 1);
            RobotCommandService.IssueSetAutoRearmOrder(new[] { on }, true, match);
            match.SpawnRobot(SideId.Orange, RobotType.CombatRobot, basePos + new Vector3(4f, 0f, -1f));
            arena.FogOfWar.RefreshVisibility();

            bool offRearmed = false;
            bool onRearmed = false;
            for (int tick = 0; tick < TickRate.TicksPerSecond * 3; tick++)
            {
                match.RunTicks(1);
                offRearmed |= off.Combat!.State is CombatRobotState.Rearming or CombatRobotState.WaitingForAmmo;
                onRearmed |= on.Combat!.State is CombatRobotState.Rearming or CombatRobotState.WaitingForAmmo;
            }

            AssertThat(off.CurrentAmmo).IsEqual(0);
            AssertThat(offRearmed).IsFalse();
            AssertThat(off.Combat!.State).IsEqual(CombatRobotState.Idle);
            AssertThat(onRearmed).IsTrue();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    private static MatchController StageMatch(ArenaBuildResult arena)
    {
        MatchController match = arena.MatchController;
        match.InitializeMatch();
        match.SetBotEnabled(false);
        arena.FogOfWar.ExploreWholeMap();
        arena.FogOfWar.ToggleFullMapReveal();
        return match;
    }

    private static Building CreateOperationalBuilding(
        ArenaBuildResult arena, MatchController match, string name, SideId side, BuildingType type, Vector3 position)
    {
        Building building = ArenaBuilder.CreateBuildingNode(name, position, side, type, arena.Config, arena.BuildingsRoot, startUnderConstruction: false);
        match.RegisterBuilding(building);
        return building;
    }

    private static bool IsNear(Robot robot, Vector3 point)
    {
        Vector3 offset = robot.GlobalPosition - point;
        return new Vector2(offset.X, offset.Z).Length() <= 2.5f;
    }
}
