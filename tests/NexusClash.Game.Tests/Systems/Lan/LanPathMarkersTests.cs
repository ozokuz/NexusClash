using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Tests.Systems.Orders;
using NexusClash.Ui.World;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Matches;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>A LAN Guest sees the Path markers (#138) of its own selected Robots, sent in the Host's snapshot.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanPathMarkersTests
{
    [TestCase]
    public void AGuestSeesTheCurrentOrderLineAndQueuedChainOfItsOwnSelectedRobot()
    {
        Node3D? hostRoot = null;
        Node3D? guestRoot = null;
        try
        {
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController hostMatch = hostNav.Arena!.MatchController;
            LanMatchSync hostSync = hostMatch.LanSync!;
            EntityId guestWorker = TestRobots.Of(hostMatch, SideId.Orange)[0].Id;
            int workerId = guestWorker.Value;
            Vector3[] points = OrderQueueTests.ThreePointsNear(hostMatch, TestRobots.PositionOf(hostMatch, guestWorker));
            AssertThat(LanTestHelper.SubmitAsGuest(hostMatch, SideId.Orange, TestRobots.Queued(MatchOrderKind.Move, SideId.Orange, [guestWorker], EntityId.None, points[0])).Succeeded).IsTrue();
            AssertThat(LanTestHelper.SubmitAsGuest(hostMatch, SideId.Orange, TestRobots.Queued(MatchOrderKind.Move, SideId.Orange, [guestWorker], EntityId.None, points[1])).Succeeded).IsTrue();
            AssertThat(LanTestHelper.SubmitAsGuest(hostMatch, SideId.Orange, TestRobots.Queued(MatchOrderKind.Move, SideId.Orange, [guestWorker], EntityId.None, points[2])).Succeeded).IsTrue();
            hostMatch.RunTicks(2);
            byte[] snapshot = LanTestHelper.SerializeGuestSnapshot(hostSync);
            LanTestHelper.CleanupLanAndUi(hostRoot);
            hostRoot = null;

            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            MatchController guestMatch = guestNav.Arena!.MatchController;
            HumanPlayerInput input = guestNav.Arena.PlayerInput;
            LanTestHelper.ApplySerializedSnapshot(guestMatch.LanSync!, snapshot);
            AssertThat(guestMatch.TryGetRobot(new EntityId(workerId), out Robot? proxy)).IsTrue();

            var markers = PathMarkers.Instantiate();
            guestRoot.AddChild(markers);
            markers.Bind(input, guestMatch);
            input.Selection.SelectSingleRobot(proxy!);
            markers.Refresh();

            AssertThat(markers.Routes.Count).IsEqual(1);
            PathMarkerRoute route = markers.Routes[0];
            AssertThat(route.CurrentPath.Count).IsGreaterEqual(2);
            AssertThat(route.CurrentPath[0].DistanceTo(proxy!.GlobalPosition)).IsLess(0.01f);
            AssertThat(Flat(route.CurrentPath[^1]).DistanceTo(Flat(points[0]))).IsLess(1.5f);
            AssertThat(route.Markers.Select(m => m.Kind)).ContainsExactly(PathMarkerKind.Move, PathMarkerKind.Move, PathMarkerKind.Move);
            AssertThat(route.QueuedChain.Count).IsEqual(3);
            AssertThat(Flat(route.QueuedChain[^1]).DistanceTo(Flat(points[2]))).IsLess(0.5f);
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
            LanTestHelper.CleanupLanAndUi(guestRoot);
        }
    }

    private static Vector2 Flat(Vector3 point) => new(point.X, point.Z);
}
