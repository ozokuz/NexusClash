using NexusClash.Simulation.Matches;
using NexusClash.Tools;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Ui.World;
using NexusClash.World;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Orders;

namespace NexusClash.Tests.Ui.World;

/// <summary>
/// Path markers (#138): the selected Robots' remaining navigation path, chained queued Orders with
/// markers colored by order kind, and a short-lived ping where each order is issued.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class PathMarkersTests
{
    [TestCase]
    public async Task SelectingARobotWalkingUpARampShowsThePathThroughTheRamp()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "PathMarkersScene" });
        Node3D root = new() { Name = "PathMarkersRoot" };
        runner.Scene().AddChild(root);
        try
        {
            GeneratedMap map = ElevationTestMaps.TwoLevelMap(withRamp: true);
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root, MatchConfig.LoadDefault(), map);
            MatchController match = arena.MatchController;
            match.InitializeMatch();
            await runner.SimulateFrames(1);
            PathMarkers markers = AddPathMarkers(root, arena);

            Robot walker = match.GetRobots(SideId.Cyan)[0];
            Vector3 goal = new(14f, 0f, 4f);
            AssertThat(RobotCommandService.IssueMoveOrder(walker, goal).AcceptedCount).IsEqual(1);
            match.RunTicks(5);
            arena.PlayerInput.Selection.SelectSingleRobot(walker);
            match.RunTicks(1);
            markers.Refresh();

            AssertThat(markers.Routes.Count).IsEqual(1);
            IReadOnlyList<Vector3> line = markers.Routes[0].CurrentPath;
            AssertThat(line.Count).IsGreater(2);
            AssertThat(line[0].DistanceTo(walker.GlobalPosition)).IsLess(0.01f);
            Vector3 end = line[^1];
            AssertThat(new Vector2(end.X - goal.X, end.Z - goal.Z).Length()).IsLess(1.5f);
            AssertThat(end.Y).IsEqualApprox(MapTerrain.LevelHeight, 0.3f);
            bool throughRamp = line.Any(p => p.X >= -4.5f && p.X <= 0.5f && p.Z >= -2.5f && p.Z <= 3.5f);
            AssertThat(throughRamp).OverrideFailureMessage($"Path {string.Join(", ", line)} skips the Ramp").IsTrue();
            AssertThat(markers.Routes[0].Markers.Select(m => m.Kind)).ContainsExactly(PathMarkerKind.Move);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    public async Task QueuedOrdersShowAsChainedSegmentsWithMarkersColoredByKind()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "PathMarkersScene" });
        Node3D root = new() { Name = "PathMarkersRoot" };
        runner.Scene().AddChild(root);
        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            match.InitializeMatch();
            await runner.SimulateFrames(1);
            PathMarkers markers = AddPathMarkers(root, arena);

            Robot worker = match.GetRobots(SideId.Cyan)[0];
            input.Selection.SelectSingleRobot(worker);
            Vector3 first = OpenGround.Near(match, worker.GlobalPosition + new Vector3(4f, 0f, 0f), 1f);
            Vector3 second = OpenGround.Near(match, worker.GlobalPosition + new Vector3(4f, 0f, 4f), 1f);

            // An Attack needs a target its Side sees: bring an enemy Robot into sight first.
            EntityId enemyId = TestRobots.Of(match, SideId.Orange)[0].Id;
            MatchStaging.WalkRobot(match, enemyId, OpenGround.Near(match, worker.GlobalPosition + new Vector3(-3f, 0f, 0f), 1f));
            match.RunTicks(1);
            AssertThat(match.TryGetRobot(enemyId, out Robot? seenEnemy)).IsTrue();
            Robot enemy = seenEnemy!;
            input.HandleRightClickTarget(root, first, shiftHeld: false);
            input.HandleRightClickTarget(root, second, shiftHeld: true);
            QueueOrderResult attack = input.IssueQueuedOrderForLocalPlayer(
                [worker], MatchOrderKind.Attack, enemy, enemy.GlobalPosition);
            AssertThat(attack.AnyAccepted).IsTrue();
            match.RunTicks(1);
            markers.Refresh();

            AssertThat(markers.Routes.Count).IsEqual(1);
            PathMarkerRoute route = markers.Routes[0];
            AssertThat(route.Markers.Select(m => m.Kind))
                .ContainsExactly(PathMarkerKind.Move, PathMarkerKind.Move, PathMarkerKind.Attack);
            AssertThat(route.QueuedChain.Count).IsEqual(3);
            AssertThat(Flat(route.QueuedChain[0], first)).IsLess(0.5f);
            AssertThat(Flat(route.QueuedChain[1], second)).IsLess(0.5f);
            AssertThat(Flat(route.QueuedChain[2], enemy.GlobalPosition)).IsLess(0.01f);
            AssertThat(markers.ColorOf(PathMarkerKind.Attack)).IsNotEqual(markers.ColorOf(PathMarkerKind.Move));
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    public async Task DeselectingHidesTheMarkersButTheOrderPingStillShows()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "PathMarkersScene" });
        Node3D root = new() { Name = "PathMarkersRoot" };
        runner.Scene().AddChild(root);
        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            match.InitializeMatch();
            await runner.SimulateFrames(1);
            PathMarkers markers = AddPathMarkers(root, arena);

            Robot worker = match.GetRobots(SideId.Cyan)[0];
            input.Selection.SelectSingleRobot(worker);
            Vector3 point = OpenGround.Near(match, worker.GlobalPosition + new Vector3(5f, 0f, 0f), 1f);
            input.HandleRightClickTarget(root, point, shiftHeld: false);
            match.RunTicks(1);
            markers.Refresh();
            AssertThat(markers.Routes.Count).IsEqual(1);

            input.Selection.Clear();
            markers.Refresh();
            AssertThat(markers.Routes.Count).IsEqual(0);
            AssertThat(markers.Pings.Count).IsEqual(1);
            AssertThat(markers.Pings[0].Kind).IsEqual(PathMarkerKind.Move);
            AssertThat(Flat(markers.Pings[0].Position, point)).IsLess(0.01f);

            markers.AdvancePings(5f);
            AssertThat(markers.Pings.Count).IsEqual(0);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    public async Task AttackMoveShowsAnAttackMoveMarkerAndPing()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "PathMarkersScene" });
        Node3D root = new() { Name = "PathMarkersRoot" };
        runner.Scene().AddChild(root);
        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            HumanPlayerInput input = arena.PlayerInput;
            match.InitializeMatch();
            await runner.SimulateFrames(1);
            PathMarkers markers = AddPathMarkers(root, arena);

            Robot combat = match.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot, OpenGround.Near(match, arena.PlayerHq.GlobalPosition + new Vector3(6f, 0f, 6f), 1f));
            MatchStaging.SetAmmo(combat, combat.MagazineCapacity);
            input.Selection.SelectSingleRobot(combat);
            Vector3 point = OpenGround.Near(match, combat.GlobalPosition + new Vector3(6f, 0f, 0f), 1f);
            input.HandleRightClickTarget(root, point, shiftHeld: false, ctrlHeld: true);
            match.RunTicks(1);
            markers.Refresh();

            AssertThat(markers.Routes.Count).IsEqual(1);
            AssertThat(markers.Routes[0].Markers.Select(m => m.Kind)).ContainsExactly(PathMarkerKind.AttackMove);
            AssertThat(markers.Pings.Select(m => m.Kind)).ContainsExactly(PathMarkerKind.AttackMove);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    private static PathMarkers AddPathMarkers(Node3D root, ArenaBuildResult arena)
    {
        var markers = PathMarkers.Instantiate();
        root.AddChild(markers);
        markers.Bind(arena.PlayerInput, arena.MatchController);
        return markers;
    }
}
