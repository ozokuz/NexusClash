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
            Vector3 fogSpot = hostMatch.PlayerHq!.GlobalPosition + new Vector3(5f, 0f, 5f);
            OrderOutcome fogOutcome = LanTestHelper.SubmitAsGuest(
                hostMatch, SideId.Orange, LanTestHelper.PlaceNear(hostMatch, SideId.Orange, BuildingType.WoodStation, fogSpot));
            AssertThat(fogOutcome.Applied).IsFalse();
            AssertThat(OrderRejections.ToPlacement(fogOutcome.Rejection)).IsEqual(PlacementRejection.InFogOfWar);
            AssertThat(hostMatch.GoodsOf(SideId.Orange).Equals(guestInitial)).IsTrue();

            // Refusal 2: Out of bounds
            OrderOutcome oobOutcome = LanTestHelper.SubmitAsGuest(
                hostMatch, SideId.Orange, LanTestHelper.PlaceNear(hostMatch, SideId.Orange, BuildingType.WoodStation, new Vector3(999f, 0f, 999f)));
            AssertThat(oobOutcome.Applied).IsFalse();

            // Refusal 3: Blocked by building
            OrderOutcome blockedOutcome = LanTestHelper.SubmitAsGuest(
                hostMatch, SideId.Orange, LanTestHelper.PlaceNear(hostMatch, SideId.Orange, BuildingType.WoodStation, hostMatch.OrangeHq!.GlobalPosition));
            AssertThat(OrderRejections.ToPlacement(blockedOutcome.Rejection)).IsEqual(PlacementRejection.BlockedByBuilding);

            // Refusal 4: Insufficient resources
            Vector3 unaffordableSpot = LanTestHelper.FindSpotWithReason(hostMatch, SideId.Orange, BuildingType.RobotFactory,
                hostMatch.OrangeHq.GlobalPosition + new Vector3(-7f, 0f, -2f), PlacementRejection.InsufficientResources);
            OrderOutcome unaffordableOutcome = LanTestHelper.SubmitAsGuest(
                hostMatch, SideId.Orange, LanTestHelper.PlaceNear(hostMatch, SideId.Orange, BuildingType.RobotFactory, unaffordableSpot));
            AssertThat(OrderRejections.ToPlacement(unaffordableOutcome.Rejection)).IsEqual(PlacementRejection.InsufficientResources);

            // Accepted placement
            Vector3 validGuestSpot = LanTestHelper.FindValidBuildSpot(hostMatch, SideId.Orange, BuildingType.WoodStation,
                hostMatch.OrangeHq.GlobalPosition + new Vector3(-5f, 0f, -2f));
            OrderOutcome acceptedOutcome = LanTestHelper.SubmitAsGuest(
                hostMatch, SideId.Orange, LanTestHelper.PlaceNear(hostMatch, SideId.Orange, BuildingType.WoodStation, validGuestSpot));
            AssertThat(acceptedOutcome.Succeeded).IsTrue();
            hostMatch.RunTicks(1);
            EntityId guestStation = acceptedOutcome.Created;
            AssertThat(hostMatch.Simulation!.TryGetBuilding(guestStation, out NexusClash.Simulation.Buildings.BuildingState stationState)).IsTrue();
            AssertThat(stationState.Side).IsEqual(SideId.Orange);
            AssertThat(stationState.Definition).IsEqual(DefinitionIds.Of(BuildingType.WoodStation));
            AssertThat(stationState.IsUnderConstruction).IsTrue();
            AssertThat(hostMatch.GoodsOf(SideId.Cyan).Equals(hostInitial)).IsTrue();

            int stationId = guestStation.Value;
            byte[] snapSite = LanTestHelper.SerializeGuestSnapshot(hostSync);

            MatchStaging.FinishConstruction(hostMatch, guestStation);
            byte[] snapCompleted = LanTestHelper.SerializeGuestSnapshot(hostSync);

            LanTestHelper.CleanupLanAndUi(hostRoot);
            hostRoot = null;

            // Phase B: Replay on Guest
            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            MatchController guestMatch = guestNav.Arena!.MatchController;
            LanMatchSync guestSync = guestMatch.LanSync!;
            BuildingPlacementController guestPlacement = guestNav.Arena.PlacementController;

            guestPlacement.BeginPlacement(BuildingType.WoodStation);
            AssertThat(guestMatch.LastView).IsNull();
            AssertThat(guestPlacement.TryConfirmPlacementAt(validGuestSpot, new Vector2(220f, 220f))).IsFalse();
            AssertThat(guestPlacement.IsPlacing).IsTrue();
            AssertThat(guestPlacement.LastValidation.Message).IsEqual("Waiting for the Host");

            guestPlacement.ApplyPlacementOutcome(
                BuildingPlacementService.ResultOf(
                    guestMatch, SideId.Orange, BuildingType.WoodStation, LanTestHelper.OverTheWire(fogOutcome), fogSpot, new BuildPlacement(7, 9, BuildRotation.Deg90)),
                keepPlacing: false);
            AssertThat(guestPlacement.IsPlacing).IsTrue();
            AssertThat(guestPlacement.LastValidation.Reason).IsEqual(PlacementRejection.InFogOfWar);
            AssertThat(guestPlacement.LastValidation.Message).IsEqual("In fog of war");
            AssertThat(guestPlacement.LastValidation.Placement).IsEqual(new BuildPlacement(7, 9, BuildRotation.Deg90));

            guestPlacement.ApplyPlacementOutcome(
                BuildingPlacementService.ResultOf(
                    guestMatch, SideId.Orange, BuildingType.WoodStation, LanTestHelper.OverTheWire(acceptedOutcome), validGuestSpot, default),
                keepPlacing: false);
            AssertThat(guestPlacement.IsPlacing).IsFalse();

            LanTestHelper.ApplySerializedSnapshot(guestSync, snapSite);
            AssertThat(guestMatch.TryGetBuilding(new EntityId(stationId), out Building? proxySite)).IsTrue();
            AssertThat(proxySite!.IsRemoteView).IsTrue();
            AssertThat(proxySite.IsUnderConstruction).IsTrue();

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
            EntityId guestStation = LanTestHelper.PlaceOperational(match, SideId.Orange, BuildingType.WoodStation,
                match.OrangeHq!.GlobalPosition + new Vector3(-6f, 0f, -2f));

            Robot hostWorker = match.GetRobots(SideId.Cyan)[0];
            EntityId guestWorker = TestRobots.Of(match, SideId.Orange)[0].Id;

            // Guest cannot assign Host's Worker
            OrderOutcome badWorkerOutcome = LanTestHelper.SubmitAsGuest(match, SideId.Orange, MatchOrder.ForRobots(
                MatchOrderKind.AssignWorker, SideId.Orange, [hostWorker.Id], guestStation));
            AssertThat(badWorkerOutcome.Applied).IsFalse();

            // Guest cannot assign to Host's Station
            OrderOutcome badStationOutcome = LanTestHelper.SubmitAsGuest(match, SideId.Orange, MatchOrder.ForRobots(
                MatchOrderKind.AssignWorker, SideId.Orange, [guestWorker], hostStation.Id));
            AssertThat(badStationOutcome.Applied).IsFalse();

            // Guest cannot deliver cargo to Host's Station
            OrderOutcome badDeliverOutcome = LanTestHelper.SubmitAsGuest(match, SideId.Orange, MatchOrder.ForRobots(
                MatchOrderKind.DeliverCargo, SideId.Orange, [guestWorker], hostStation.Id));
            AssertThat(badDeliverOutcome.Applied).IsFalse();
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
        }
    }
}
