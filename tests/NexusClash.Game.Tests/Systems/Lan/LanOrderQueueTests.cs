using System.Collections.Generic;
using GdUnit4;
using Godot;
using NexusClash.Entities.Units;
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
    public void AQueuedOrderSurvivesTheWireAndTheHostQueuesItForTheGuestsUnits()
    {
        Node3D? hostRoot = null;
        try
        {
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController match = hostNav.Arena!.MatchController;
            // The Guest's Units are out of the Host's sight, so the Host has no node for them.
            EntityId guestWorker = TestUnits.Of(match, SideId.Orange)[0].Id;
            Unit hostWorker = match.GetUnits(SideId.Cyan)[0];
            AssertThat(match.TryGetUnit(guestWorker, out _)).IsFalse();
            Vector3[] points = OrderQueueTests.ThreePointsNear(match, TestUnits.PositionOf(match, guestWorker));

            // The first queued Order starts at once on an idle Unit; the next one waits its turn.
            AssertThat(LanTestHelper.SubmitAsGuest(match, SideId.Orange, TestUnits.Queued(
                MatchOrderKind.Move, SideId.Orange, [guestWorker], EntityId.None, points[0])).Succeeded).IsTrue();
            AssertThat(TestUnits.State(match, guestWorker).Mover.IsMoving).IsTrue();
            AssertThat(LanTestHelper.SubmitAsGuest(match, SideId.Orange, TestUnits.Queued(
                MatchOrderKind.Move, SideId.Orange, [guestWorker], EntityId.None, points[1])).Succeeded).IsTrue();
            AssertThat(TestUnits.State(match, guestWorker).Queue.Count).IsEqual(1);

            // A Guest can't queue Orders for the Host's Units.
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
    public void AGuestIsToldAtOnceWhenNoneOfItsUnitsCanTakeTheQueuedOrder()
    {
        Node3D? hostRoot = null;
        Node3D? guestRoot = null;
        try
        {
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController hostMatch = hostNav.Arena!.MatchController;
            int workerId = TestUnits.Of(hostMatch, SideId.Orange)[0].Id.Value;
            byte[] snapshot = LanTestHelper.SerializeGuestSnapshot(hostMatch.LanSync!);
            LanTestHelper.CleanupLanAndUi(hostRoot);
            hostRoot = null;

            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            MatchController guestMatch = guestNav.Arena!.MatchController;
            LanTestHelper.ApplySerializedSnapshot(guestMatch.LanSync!, snapshot);
            AssertThat(guestMatch.TryGetUnit(new EntityId(workerId), out Unit? worker)).IsTrue();

            QueueOrderResult result = guestNav.Arena.PlayerInput.IssueQueuedOrderForLocalPlayer(
                [worker!], MatchOrderKind.Rearm, null, worker!.GlobalPosition, Vector2.Zero);
            AssertThat(result.AnyAccepted).IsFalse();
            AssertThat(result.FailureReason).IsEqual(OrderRejectionText.CannotRearm);
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
            LanTestHelper.CleanupLanAndUi(guestRoot);
        }
    }
}
