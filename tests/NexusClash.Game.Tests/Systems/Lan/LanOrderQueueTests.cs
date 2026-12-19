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
            LanMatchSync hostSync = match.LanSync!;
            Robot guestWorker = match.GetRobots(SideId.Orange)[0];
            Robot hostWorker = match.GetRobots(SideId.Cyan)[0];
            Vector3[] points = OrderQueueTests.ThreePointsNear(match, guestWorker.GlobalPosition);

            byte[] bytes;
            using (PacketWriter writer = new(64))
            {
                LanMessages.WriteQueuedOrder(writer, MatchOrderKind.Move, [guestWorker.Id.Value], 0, points[1]);
                bytes = writer.ToArray();
            }

            List<int> robotIds = new();
            using (PacketReader reader = new(bytes))
            {
                LanMessages.ReadQueuedOrder(reader, out MatchOrderKind kind, robotIds, out int targetId, out Vector3 point);
                AssertThat(kind).IsEqual(MatchOrderKind.Move);
                AssertThat(robotIds).ContainsExactly(guestWorker.Id.Value);
                AssertThat(targetId).IsEqual(0);
                AssertThat(point).IsEqual(points[1]);
            }

            // The first queued Order starts at once on an idle Robot; the next one waits its turn.
            hostSync.ExecuteValidatedQueuedOrderForSide(SideId.Orange, MatchOrderKind.Move, robotIds, 0, points[0], false);
            AssertThat(TestTicks.ApplyOrders(match).Succeeded).IsTrue();
            AssertThat(guestWorker.Mover!.IsMoving).IsTrue();
            hostSync.ExecuteValidatedQueuedOrderForSide(SideId.Orange, MatchOrderKind.Move, robotIds, 0, points[1], false);
            AssertThat(TestTicks.ApplyOrders(match).Succeeded).IsTrue();
            AssertThat(guestWorker.OrderQueue.Count).IsEqual(1);

            // A Guest can't queue Orders for the Host's Robots.
            QueueOrderResult stolen = hostSync.ExecuteValidatedQueuedOrderForSide(
                SideId.Orange, MatchOrderKind.Move, [hostWorker.Id.Value], 0, points[2], false);
            OrderOutcome stolenOutcome = TestTicks.ApplyOrders(match);
            AssertThat(stolenOutcome.Applied).IsFalse();
            AssertThat(hostWorker.Mover!.IsMoving).IsFalse();
            AssertThat(hostWorker.OrderQueue.Count).IsEqual(0);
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
            int workerId = hostMatch.GetRobots(SideId.Orange)[0].Id.Value;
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
