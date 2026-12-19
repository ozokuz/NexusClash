using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Tests.Systems.Orders;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Matches;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>A Guest's queued Orders (#137) reach the Host, which checks ownership before queuing them.</summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class LanOrderQueueTests
{
    [TestCase]
    public void AQueuedOrderSurvivesTheWireAndTheHostQueuesItForTheGuestsRobots()
    {
        Node3D? hostRoot = null;
        try
        {
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController match = hostNav.Arena!.MatchController;
            // The Guest's Robots are out of the Host's sight, so the Host has no node for them.
            EntityId guestWorker = TestRobots.Of(match, SideId.Orange)[0].Id;
            Robot hostWorker = match.GetRobots(SideId.Cyan)[0];
            AssertThat(match.TryGetRobot(guestWorker, out _)).IsFalse();
            Vector3[] points = OrderQueueTests.ThreePointsNear(match, TestRobots.PositionOf(match, guestWorker));

            // The first queued Order starts at once on an idle Robot; the next one waits its turn.
            AssertThat(LanTestHelper.SubmitAsGuest(match, SideId.Orange, TestRobots.Queued(
                MatchOrderKind.Move, SideId.Orange, [guestWorker], EntityId.None, points[0])).Succeeded).IsTrue();
            AssertThat(TestRobots.State(match, guestWorker).Mover.IsMoving).IsTrue();
            AssertThat(LanTestHelper.SubmitAsGuest(match, SideId.Orange, TestRobots.Queued(
                MatchOrderKind.Move, SideId.Orange, [guestWorker], EntityId.None, points[1])).Succeeded).IsTrue();
            AssertThat(TestRobots.State(match, guestWorker).Queue.Count).IsEqual(1);

            // A Guest can't queue Orders for the Host's Robots.
            OrderOutcome stolenOutcome = LanTestHelper.SubmitAsGuest(match, SideId.Orange, MatchOrders.Queued(
                MatchOrderKind.Move, [hostWorker], null, points[2], 1f, 0.5f) with
            { Side = SideId.Orange });
            AssertThat(stolenOutcome.Applied).IsFalse();
            AssertThat(hostWorker.Mover!.IsMoving).IsFalse();
            AssertThat(hostWorker.SimulationState!.Queue.Count).IsEqual(0);
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
        }
    }

    [TestCase]
    public void AGuestIsToldAtOnceWhenNoneOfItsRobotsCanTakeTheQueuedOrder()
    {
        Node3D? hostRoot = null;
        Node3D? guestRoot = null;
        try
        {
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController hostMatch = hostNav.Arena!.MatchController;
            int workerId = TestRobots.Of(hostMatch, SideId.Orange)[0].Id.Value;
            byte[] snapshot = LanTestHelper.SerializeGuestSnapshot(hostMatch.LanSync!);
            LanTestHelper.CleanupLanAndUi(hostRoot);
            hostRoot = null;

            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            MatchController guestMatch = guestNav.Arena!.MatchController;
            LanTestHelper.ApplySerializedSnapshot(guestMatch.LanSync!, snapshot);
            AssertThat(guestMatch.TryGetRobot(new EntityId(workerId), out Robot? worker)).IsTrue();

            QueueOrderResult result = guestNav.Arena.PlayerInput.IssueQueuedOrderForLocalPlayer(
                [worker!], MatchOrderKind.Rearm, null, worker!.GlobalPosition, Vector2.Zero);
            AssertThat(result.AnyAccepted).IsFalse();
            AssertThat(result.FailureReason).IsEqual(QueueableOrders.CombatRobotsOnlyRefusal);
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
            LanTestHelper.CleanupLanAndUi(guestRoot);
        }
    }
}
