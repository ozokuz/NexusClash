using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Tools;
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
/// Auto-rearm's input and views (#136): the toggle goes through the command service as a recorded
/// order the Robot views follow across a keyframe restore, and a Robot rearming by itself shows its
/// Rearm and Attack-move path markers. The Auto-rearm rules are simulation tests (AutoRearmTests).
/// </summary>
[TestSuite]
public sealed class AutoRearmTests
{
    private const int MaxTicks = TickRate.TicksPerSecond * 60;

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
            Building factory = CreateOperationalBuilding(arena, match, "CyanMunitions", SideId.Cyan, BuildingIds.MunitionsFactory, basePos + new Vector3(-12f, 0f, 12f));

            Robot attacker = match.SpawnRobot(SideId.Cyan, RobotType.CombatRobot, basePos);
            MatchStaging.SetAmmo(attacker, 1);
            AssertThat(RobotCommandService.IssueSetAutoRearmOrder(new[] { attacker }, true, match).AllAccepted).IsTrue();

            Building station = CreateOperationalBuilding(arena, match, "OrangeStation", SideId.Orange, BuildingIds.WoodStation, basePos + new Vector3(8f, 0f, 3f));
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
    public async Task TheToggleIsARecordedOrderAndTheViewsFollowAKeyframeRestore()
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

            RobotCommandService.IssueSetAutoRearmOrder(new[] { combat, worker }, true, match);
            OrderOutcome outcome = TestTicks.ApplyOrders(match);
            AssertThat(outcome.Accepted).IsEqual(1);
            AssertThat(outcome.Refused).IsEqual(1);
            AssertThat(combat.Combat!.AutoRearm).IsTrue();

            AssertThat(recorded.Count).IsEqual(1);
            MatchOrder toggle = recorded[0];
            AssertThat(toggle.Kind).IsEqual(MatchOrderKind.SetAutoRearm);
            AssertThat(toggle.Value).IsEqual(1);
            AssertThat(toggle.Robots).ContainsExactly(combat.Id, worker.Id);

            SimulationKeyframe onFrame = match.CaptureKeyframe();
            match.RestoreKeyframe(offFrame);
            AssertThat(combat.Combat.AutoRearm).IsFalse();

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
        ArenaBuildResult arena, MatchController match, string name, SideId side, DefinitionId type, Vector3 position)
    {
        Building building = ArenaBuilder.CreateBuildingNode(name, position, side, type, arena.Config, arena.BuildingsRoot, startUnderConstruction: false);
        match.RegisterBuilding(building);
        return building;
    }
}
