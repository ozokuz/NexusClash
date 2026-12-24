using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Systems.Construction;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// Placement queries (#54): a Guest's preview over its Team's Idle Robots asks the Host, whose match
/// alone can tell whether they have room to step off, and shows the Host's answer once it is in.
/// </summary>
[TestSuite]
public sealed class LanPlacementQueryTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void TheHostAnswersAGuestsPlacementQueryWithItsMatchsCheck()
    {
        Node3D? hostRoot = null;
        try
        {
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController hostMatch = hostNav.Arena!.MatchController;
            LanSession guest = LanTestHelper.Partners[0];
            (PlacementQuery query, EntityId idle, _) = StageIdleOrangeRobotOnASite(hostMatch);

            PlacementAnswer? answer = null;
            guest.PlacementAnswerReceived += (_, reader) => answer = PlacementQueryCodec.ReadAnswer(reader);
            using (PacketWriter writer = new(32))
            {
                PlacementQueryCodec.Write(writer, query);
                guest.SendMessageToHost(LanMessages.PlacementQuery, writer);
            }

            AssertThat(LanTestHelper.PumpLoopback(() => answer != null)).IsTrue();
            AssertThat(answer!.Value.Query).IsEqual(query);
            AssertThat(answer.Value.Rejection).IsEqual(PlacementRejection.None);
            AssertThat(answer.Value.RobotsToMove).Contains(idle);
            AssertThat(answer.Value.RobotsToMove.Equals(hostMatch.Simulation!.CheckPlacement(SideId.Orange, query.Building, query.Placement).RobotsToMove)).IsTrue();
            AssertThat(hostMatch.LanSync!.PlacementQueriesAnswered).IsEqual(1);
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AGuestsPreviewAsksTheHostAndShowsItsAnswer()
    {
        Node3D? hostRoot = null;
        Node3D? guestRoot = null;
        try
        {
            // Phase A: the Host's match, an Orange Idle Robot on the spot, as the Guest's snapshot shows it.
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController hostMatch = hostNav.Arena!.MatchController;
            (PlacementQuery query, EntityId idle, Vector3 spot) = StageIdleOrangeRobotOnASite(hostMatch);
            byte[] snapshot = LanTestHelper.SerializeGuestSnapshot(hostMatch.LanSync!);
            LanTestHelper.CleanupLanAndUi(hostRoot);
            hostRoot = null;

            // Phase B: the Guest previews from that snapshot.
            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            MatchController guestMatch = guestNav.Arena!.MatchController;
            LanMatchSync guestSync = guestMatch.LanSync!;
            BuildingPlacementController placement = guestNav.Arena.PlacementController;
            LanTestHelper.ApplySerializedSnapshot(guestSync, snapshot);
            AssertThat(guestMatch.TryGetRobot(idle, out Robot? robot)).IsTrue();

            // Before the Host answers, the view's answer shows, and the Guest has asked once.
            placement.BeginPlacement(BuildingIds.WoodStation);
            placement.UpdatePreviewAt(spot, new Vector2(300f, 300f));
            AssertThat(placement.LastValidation.Placement).IsEqual(query.Placement);
            AssertThat(placement.PreviewState).IsEqual(PlacementPreviewState.Valid);
            AssertThat(robot!.IsMarkedToMove).IsTrue();
            AssertThat(guestSync.PlacementQueriesSent).IsEqual(1);
            placement.UpdatePreviewAt(spot, new Vector2(300f, 300f));
            AssertThat(guestSync.PlacementQueriesSent).IsEqual(1);

            // The Host finds no room for the Robot: the Guest's preview turns red with it.
            guestSync.ApplyPlacementAnswer(new PlacementAnswer(query, guestMatch.LastView!.Tick, PlacementRejection.BlockedByRobot, []));
            placement.UpdatePreviewAt(spot, new Vector2(300f, 300f));
            AssertThat(placement.PreviewState).IsEqual(PlacementPreviewState.Invalid);
            AssertThat(placement.LastValidation.Message).IsEqual("Blocked by Robot");
            AssertThat(robot.IsMarkedToMove).IsFalse();
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
            LanTestHelper.CleanupLanAndUi(guestRoot);
        }
    }

    /// <summary>
    /// An Orange Idle Worker on a free Wood Station spot by Orange's HQ in <paramref name="host"/>,
    /// the query naming that spot and its footprint centre.
    /// </summary>
    private static (PlacementQuery Query, EntityId Idle, Vector3 Spot) StageIdleOrangeRobotOnASite(MatchController host)
    {
        host.FogOfWar!.RefreshVisibility();
        Vector3 spot = LanTestHelper.FindValidBuildSpot(host, SideId.Orange, BuildingIds.WoodStation, host.OrangeHq!.GlobalPosition + new Vector3(-5f, 0f, -2f));
        EntityId idle = MatchStaging.SpawnRobot(host, SideId.Orange, RobotType.Worker, spot);
        host.RunTicks(1);
        PlacementValidationResult check = BuildingPlacementService.ValidatePlacement(SideId.Orange, BuildingIds.WoodStation, spot, host);
        AssertThat(check.RobotsToMove).Contains(idle);
        return (new PlacementQuery(BuildingIds.WoodStation, check.Placement), idle, check.PlacementPosition);
    }
}
