using GdUnit4;
using Godot;
using NexusClash.Simulation.Orders;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Construction;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Hud.SelectionPanel;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>A Guest's Deconstruct and Demolish Orders go through the Host, and the Guest sees the Deconstruct.</summary>
[TestSuite]
public sealed class LanBuildingRemovalTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void TheHostAppliesAGuestsRemovalOrdersOnlyOnItsOwnBuildingsAndTheGuestSeesTheDeconstruct()
    {
        Node3D? hostRoot = null;
        Node3D? guestRoot = null;
        try
        {
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController hostMatch = hostNav.Arena!.MatchController;
            hostMatch.FogOfWar!.RefreshVisibility();
            LanMatchSync hostSync = hostMatch.LanSync!;
            hostMatch.SetGoods(SideId.Cyan, new GoodAmounts(500, 500));
            hostMatch.SetGoods(SideId.Orange, new GoodAmounts(500, 500));

            Building hostTurret = LanTestHelper.PlaceOperationalBuilding(hostMatch, SideId.Cyan, BuildingType.Turret,
                hostMatch.PlayerHq!.GlobalPosition + new Vector3(6f, 0f, 2f));
            Building guestFactory = LanTestHelper.PlaceOperationalBuilding(hostMatch, SideId.Orange, BuildingType.MetalFactory,
                hostMatch.OrangeHq!.GlobalPosition + new Vector3(-6f, 0f, -2f));
            Building guestTurret = LanTestHelper.PlaceOperationalBuilding(hostMatch, SideId.Orange, BuildingType.Turret,
                hostMatch.OrangeHq.GlobalPosition + new Vector3(-2f, 0f, -6f));

            hostSync.ExecuteValidatedBuildingRemovalForSide(SideId.Orange, hostTurret.Id.Value, BuildingRemovalAction.Demolish, sendFeedbackToGuest: false);
            AssertThat(TestTicks.ApplyOrders(hostMatch).Applied).IsFalse();
            hostSync.ExecuteValidatedBuildingRemovalForSide(SideId.Orange, hostTurret.Id.Value, BuildingRemovalAction.Deconstruct, sendFeedbackToGuest: false);
            AssertThat(TestTicks.ApplyOrders(hostMatch).Applied).IsFalse();
            AssertThat(hostTurret.IsAlive).IsTrue();
            AssertThat(hostTurret.IsDeconstructing).IsFalse();
            hostSync.ExecuteValidatedBuildingRemovalForSide(SideId.Orange, hostMatch.OrangeHq.Id.Value, BuildingRemovalAction.Demolish, sendFeedbackToGuest: false);
            AssertThat(TestTicks.ApplyOrders(hostMatch).Applied).IsFalse();

            hostSync.ExecuteValidatedBuildingRemovalForSide(SideId.Orange, guestFactory.Id.Value, BuildingRemovalAction.Deconstruct, sendFeedbackToGuest: false);
            AssertThat(TestTicks.ApplyOrders(hostMatch).Applied).IsTrue();
            // The Host's Cyan view does not see the Guest's factory: the match holds the Deconstruct.
            AssertThat(guestFactory.BoundState!.IsDeconstructing).IsTrue();
            hostMatch.RunTicks(TickRate.TicksPerSecond);
            MatchStaging.Damage(guestTurret, 1);
            byte[] snapshot = LanTestHelper.SerializeGuestSnapshot(hostSync);
            int guestFactoryId = guestFactory.Id.Value;
            int guestTurretId = guestTurret.Id.Value;

            hostSync.ExecuteValidatedBuildingRemovalForSide(SideId.Orange, guestFactory.Id.Value, BuildingRemovalAction.CancelDeconstruct, sendFeedbackToGuest: false);
            AssertThat(TestTicks.ApplyOrders(hostMatch).Applied).IsTrue();
            AssertThat(guestFactory.BoundState!.IsDeconstructing).IsFalse();
            hostSync.ExecuteValidatedBuildingRemovalForSide(SideId.Orange, guestTurret.Id.Value, BuildingRemovalAction.Demolish, sendFeedbackToGuest: false);
            AssertThat(TestTicks.ApplyOrders(hostMatch).Applied).IsFalse();
            AssertThat(guestTurret.IsAlive).IsTrue();

            LanTestHelper.CleanupLanAndUi(hostRoot);
            hostRoot = null;

            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            MatchController guestMatch = guestNav.Arena!.MatchController;
            LanTestHelper.ApplySerializedSnapshot(guestMatch.LanSync!, snapshot);

            AssertThat(guestMatch.TryGetBuilding(new EntityId(guestFactoryId), out Building? factoryProxy)).IsTrue();
            AssertThat(factoryProxy!.IsDeconstructing).IsTrue();
            AssertThat(factoryProxy.IsOperational).IsFalse();
            AssertThat(factoryProxy.DeconstructProgress).IsGreater(0.1f);
            AssertThat(guestMatch.TryGetBuilding(new EntityId(guestTurretId), out Building? turretProxy)).IsTrue();
            AssertThat(turretProxy!.IsUnderAttack).IsTrue();
            AssertThat(turretProxy.UnderAttackSecondsRemaining).IsGreater(4f);
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
            LanTestHelper.CleanupLanAndUi(guestRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void AGuestsFirstDemolishPressAsksToConfirmInsteadOfSendingTheOrder()
    {
        Node3D? hostRoot = null;
        Node3D? guestRoot = null;
        try
        {
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController hostMatch = hostNav.Arena!.MatchController;
            hostMatch.FogOfWar!.RefreshVisibility();
            hostMatch.SetGoods(SideId.Orange, new GoodAmounts(500, 500));
            Building guestTurret = LanTestHelper.PlaceOperationalBuilding(hostMatch, SideId.Orange, BuildingType.Turret,
                hostMatch.OrangeHq!.GlobalPosition + new Vector3(-2f, 0f, -6f));
            int guestTurretId = guestTurret.Id.Value;
            byte[] snapshot = LanTestHelper.SerializeGuestSnapshot(hostMatch.LanSync!);
            LanTestHelper.CleanupLanAndUi(hostRoot);
            hostRoot = null;

            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            MatchController guestMatch = guestNav.Arena!.MatchController;
            LanTestHelper.ApplySerializedSnapshot(guestMatch.LanSync!, snapshot);
            AssertThat(guestMatch.TryGetBuilding(new EntityId(guestTurretId), out Building? turretProxy)).IsTrue();

            BuildingRemovalBar bar = guestNav.Hud!.SelectionView.RemovalBar;
            bar.Refresh(turretProxy, true, guestMatch);
            AssertThat(bar.DemolishButton.Text).IsEqual("Demolish");
            bar.DemolishButton.InvokeClick();
            guestMatch.RunTicks(1);
            AssertThat(bar.DemolishButton.Text).IsEqual("Confirm Demolish");
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
            LanTestHelper.CleanupLanAndUi(guestRoot);
        }
    }
}
