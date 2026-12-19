using NexusClash.Simulation.Buildings;
using GdUnit4;
using Godot;
using NexusClash.Simulation.Orders;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Construction;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Matches;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// Port of Unity's LanConstructionAndGatheringVerifier:
/// - Host placement preview, validation, refusal, acceptance, and Esc priority
/// - Guest placement outcomes (refusal & acceptance), Esc priority, and construction site replication
/// - Worker assignment, build orders, cargo delivery, and Deposit depletion replication
/// </summary>
[TestSuite]
public sealed class LanConstructionAndGatheringTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void HostPlacementPreviewValidationAndEscape()
    {
        Node3D? hostRoot = null;
        try
        {
            NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController match = nav.Arena!.MatchController;
            match.FogOfWar!.RefreshVisibility();
            BuildingPlacementController placement = nav.Arena.PlacementController;
            MatchFlowController? flow = nav.MatchFlow;
            ArenaHudController? hud = nav.Hud;

            // 1. Esc cancels placement BEFORE opening pause menu
            placement.BeginPlacement(BuildingType.WoodStation);
            AssertThat(placement.IsPlacing).IsTrue();
            AssertThat(flow!.CurrentScreen).IsEqual(MatchFlowScreen.Playing);

            flow.HandleEscapePressed();
            AssertThat(placement.IsPlacing).IsFalse();
            AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Playing);

            flow.HandleEscapePressed();
            AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Paused);
            flow.ResumeMatch();
            AssertThat(flow.CurrentScreen).IsEqual(MatchFlowScreen.Playing);

            // 2. Host refused placement in fog of war
            GoodAmounts beforeHost = match.GoodsOf(SideId.Cyan);
            placement.BeginPlacement(BuildingType.WoodStation);
            Vector3 fogSpot = match.OrangeHq!.GlobalPosition + new Vector3(-5f, 0f, -5f);
            bool fogPlaced = placement.TryConfirmPlacementAt(fogSpot, new Vector2(200f, 200f));
            AssertThat(fogPlaced).IsFalse();
            AssertThat(placement.IsPlacing).IsTrue();
            AssertThat(placement.LastValidation.Reason).IsEqual(PlacementRejection.InFogOfWar);
            AssertThat(hud!.CursorMessage.IsVisible).IsTrue();
            AssertThat(match.GoodsOf(SideId.Cyan).Equals(beforeHost)).IsTrue();

            // 3. Host accepted placement near PlayerHq
            Vector3 validSpot = LanTestHelper.FindValidBuildSpot(match, SideId.Cyan, BuildingType.WoodStation,
                match.PlayerHq!.GlobalPosition + new Vector3(5f, 0f, 2f));
            bool placedOk = placement.TryConfirmPlacementAt(validSpot, new Vector2(220f, 220f));
            AssertThat(placedOk).IsTrue();
            AssertThat(placement.IsPlacing).IsFalse();

            match.RunTicks(1);
            GoodAmounts cost = match.Config!.GetBuildingCost(BuildingType.WoodStation);
            AssertThat(match.GoodsOf(SideId.Cyan).Wood).IsEqual(beforeHost.Wood - cost.Wood);
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void GuestPlacementOutcomesValidationAndSnapshotReplication()
    {
        Node3D? hostRoot = null;
        Node3D? guestRoot = null;
        try
        {
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController hostMatch = hostNav.Arena!.MatchController;
            hostMatch.FogOfWar!.RefreshVisibility();
            LanMatchSync hostSync = hostMatch.LanSync!;

            GoodAmounts guestInitial = hostMatch.GoodsOf(SideId.Orange);
            GoodAmounts hostInitial = hostMatch.GoodsOf(SideId.Cyan);

            // Refusal 1: Fog of war
            bool fogAccepted = hostSync.ExecuteValidatedPlaceBuildingForSide(
                SideId.Orange, BuildingType.WoodStation,
                hostMatch.PlayerHq!.GlobalPosition + new Vector3(5f, 0f, 5f),
                keepPlacing: false, out PlacementValidationResult fogVal, sendOutcomeToGuest: false);
            AssertThat(fogAccepted).IsFalse();
            AssertThat(fogVal.Reason).IsEqual(PlacementRejection.InFogOfWar);
            AssertThat(hostMatch.GoodsOf(SideId.Orange).Equals(guestInitial)).IsTrue();
            byte[] wireRefused = LanTestHelper.SerializePlacementOutcome(false, fogVal.Reason, fogVal.Message, fogVal.PlacementPosition, false);

            // Refusal 2: Out of bounds
            bool oobAccepted = hostSync.ExecuteValidatedPlaceBuildingForSide(
                SideId.Orange, BuildingType.WoodStation, new Vector3(999f, 0f, 999f),
                keepPlacing: false, out PlacementValidationResult oobVal, sendOutcomeToGuest: false);
            AssertThat(oobAccepted).IsFalse();
            AssertThat(oobVal.Reason).IsEqual(PlacementRejection.OutOfBounds);

            // Refusal 3: Blocked by building
            bool blockedAccepted = hostSync.ExecuteValidatedPlaceBuildingForSide(
                SideId.Orange, BuildingType.WoodStation, hostMatch.OrangeHq!.GlobalPosition,
                keepPlacing: false, out PlacementValidationResult blockedVal, sendOutcomeToGuest: false);
            AssertThat(blockedAccepted).IsFalse();
            AssertThat(blockedVal.Reason).IsEqual(PlacementRejection.BlockedByBuilding);

            // Refusal 4: Insufficient resources
            Vector3 unaffordableSpot = LanTestHelper.FindSpotWithReason(hostMatch, SideId.Orange, BuildingType.RobotFactory,
                hostMatch.OrangeHq.GlobalPosition + new Vector3(-7f, 0f, -2f), PlacementRejection.InsufficientResources);
            bool unaffordableAccepted = hostSync.ExecuteValidatedPlaceBuildingForSide(
                SideId.Orange, BuildingType.RobotFactory, unaffordableSpot,
                keepPlacing: false, out PlacementValidationResult unaffVal, sendOutcomeToGuest: false);
            AssertThat(unaffordableAccepted).IsFalse();
            AssertThat(unaffVal.Reason).IsEqual(PlacementRejection.InsufficientResources);

            // Accepted placement
            Vector3 validGuestSpot = LanTestHelper.FindValidBuildSpot(hostMatch, SideId.Orange, BuildingType.WoodStation,
                hostMatch.OrangeHq.GlobalPosition + new Vector3(-5f, 0f, -2f));
            bool accepted = hostSync.ExecuteValidatedPlaceBuildingForSide(
                SideId.Orange, BuildingType.WoodStation, validGuestSpot,
                keepPlacing: false, out PlacementValidationResult accVal, sendOutcomeToGuest: false);
            OrderOutcome acceptedOutcome = TestTicks.ApplyOrders(hostMatch);
            AssertThat(accepted).IsTrue();
            hostMatch.RunTicks(1);
            Building? guestStation = LanTestHelper.LastBuildingOf(hostMatch, SideId.Orange, BuildingType.WoodStation);
            AssertThat(guestStation).IsNotNull();
            AssertThat(guestStation!.Side).IsEqual(SideId.Orange);
            AssertThat(guestStation.IsUnderConstruction).IsTrue();
            AssertThat(hostMatch.GoodsOf(SideId.Cyan).Equals(hostInitial)).IsTrue();

            int stationId = guestStation.Id.Value;
            byte[] wireAccepted = LanTestHelper.SerializePlacementOutcome(true, PlacementRejection.None, "", accVal.PlacementPosition, false);
            byte[] snapSite = LanTestHelper.SerializeGuestSnapshot(hostSync);

            MatchStaging.FinishConstruction(guestStation);
            byte[] snapCompleted = LanTestHelper.SerializeGuestSnapshot(hostSync);

            LanTestHelper.CleanupLanAndUi(hostRoot);
            hostRoot = null;

            // Phase B: Replay on Guest
            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            MatchController guestMatch = guestNav.Arena!.MatchController;
            LanMatchSync guestSync = guestMatch.LanSync!;
            BuildingPlacementController guestPlacement = guestNav.Arena.PlacementController;

            guestPlacement.BeginPlacement(BuildingType.WoodStation);
            LanTestHelper.ApplySerializedPlacementOutcome(guestSync, wireRefused);
            AssertThat(guestPlacement.IsPlacing).IsTrue();
            AssertThat(guestSync.LastPlacementAccepted).IsFalse();
            AssertThat(guestSync.LastPlacementRejection).IsEqual(PlacementRejection.InFogOfWar);

            LanTestHelper.ApplySerializedPlacementOutcome(guestSync, wireAccepted);
            AssertThat(guestPlacement.IsPlacing).IsFalse();
            AssertThat(guestSync.LastPlacementAccepted).IsTrue();

            LanTestHelper.ApplySerializedSnapshot(guestSync, snapSite);
            AssertThat(guestMatch.TryGetBuilding(new EntityId(stationId), out Building? proxySite)).IsTrue();
            AssertThat(proxySite!.IsRemoteView).IsTrue();
            AssertThat(proxySite.IsUnderConstruction).IsTrue();
            AssertThat(proxySite.NavObstacle == null || !proxySite.NavObstacle.BlocksNavigation).IsTrue();

            LanTestHelper.ApplySerializedSnapshot(guestSync, snapCompleted);
            AssertThat(proxySite.IsUnderConstruction).IsFalse();
            AssertThat(proxySite.IsOperational).IsTrue();
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
            LanTestHelper.CleanupLanAndUi(guestRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void WorkerAssignmentBuildOrderOwnershipValidation()
    {
        Node3D? hostRoot = null;
        try
        {
            NavSceneRoot nav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController match = nav.Arena!.MatchController;
            match.FogOfWar!.RefreshVisibility();
            LanMatchSync sync = match.LanSync!;

            Building hostStation = LanTestHelper.PlaceOperationalBuilding(match, SideId.Cyan, BuildingType.WoodStation,
                match.PlayerHq!.GlobalPosition + new Vector3(6f, 0f, 2f));
            Building guestStation = LanTestHelper.PlaceOperationalBuilding(match, SideId.Orange, BuildingType.WoodStation,
                match.OrangeHq!.GlobalPosition + new Vector3(-6f, 0f, -2f));

            Robot hostWorker = match.GetRobots(SideId.Cyan)[0];
            Robot guestWorker = match.GetRobots(SideId.Orange)[0];

            // Guest cannot assign Host's Worker
            AssignWorkerOrderResult badWorker = sync.ExecuteValidatedAssignWorkerForSide(
                SideId.Orange, new[] { hostWorker.Id.Value }, guestStation.Id.Value, sendFeedbackToGuest: false);
            OrderOutcome badWorkerOutcome = TestTicks.ApplyOrders(match);
            AssertThat(badWorkerOutcome.Applied).IsFalse();

            // Guest cannot assign to Host's Station
            AssignWorkerOrderResult badStation = sync.ExecuteValidatedAssignWorkerForSide(
                SideId.Orange, new[] { guestWorker.Id.Value }, hostStation.Id.Value, sendFeedbackToGuest: false);
            OrderOutcome badStationOutcome = TestTicks.ApplyOrders(match);
            AssertThat(badStationOutcome.Applied).IsFalse();

            // Guest cannot deliver cargo to Host's Station
            DeliverCargoOrderResult badDeliver = sync.ExecuteValidatedDeliverCargoForSide(
                SideId.Orange, new[] { guestWorker.Id.Value }, hostStation.Id.Value, sendFeedbackToGuest: false);
            OrderOutcome badDeliverOutcome = TestTicks.ApplyOrders(match);
            AssertThat(badDeliverOutcome.Applied).IsFalse();
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
        }
    }
}
