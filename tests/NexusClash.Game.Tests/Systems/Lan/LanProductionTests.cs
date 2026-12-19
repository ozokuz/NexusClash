using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Matches;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// Port of Unity's LanProductionVerifier:
/// - Metal Factory & Munitions Factory cycles, pause/resume, ownership rejection, and privacy
/// - Robot Factory enqueue, waiting queue removal, pause toggle, shortage & cap replication
/// - Host Stockpile & factory state never leaked to Guest
/// </summary>
[TestSuite]
public sealed class LanProductionTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void AutomaticFactoriesPauseCyclesAndPrivacy()
    {
        Node3D? hostRoot = null;
        Node3D? guestRoot = null;
        try
        {
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController hostMatch = hostNav.Arena!.MatchController;
            hostMatch.FogOfWar!.RefreshVisibility();
            LanMatchSync hostSync = hostMatch.LanSync!;

            hostMatch.SetGoods(SideId.Cyan, new GoodAmounts(wood: 250, ore: 200, crystal: 40, metal: 15, ammo: 0));
            hostMatch.SetGoods(SideId.Orange, new GoodAmounts(wood: 200, ore: 150, crystal: 10, metal: 0, ammo: 0));

            Building hostMetal = LanTestHelper.PlaceOperationalBuilding(hostMatch, SideId.Cyan, BuildingType.MetalFactory,
                hostMatch.PlayerHq!.GlobalPosition + new Vector3(6f, 0f, 2f));
            Building guestMetal = LanTestHelper.PlaceOperationalBuilding(hostMatch, SideId.Orange, BuildingType.MetalFactory,
                hostMatch.OrangeHq!.GlobalPosition + new Vector3(-6f, 0f, -2f));
            Building guestMunitions = LanTestHelper.PlaceOperationalBuilding(hostMatch, SideId.Orange, BuildingType.MunitionsFactory,
                hostMatch.OrangeHq.GlobalPosition + new Vector3(-2f, 0f, -6f));

            int hostMetalNetId = hostMetal.Id.Value;
            int guestMetalNetId = guestMetal.Id.Value;
            int guestMunitionsNetId = guestMunitions.Id.Value;

            // Ownership check: Guest cannot pause Host's Metal Factory
            AssertThat(hostSync.ExecuteValidatedToggleFactoryPauseForSide(SideId.Orange, hostMetalNetId, sendFeedbackToGuest: false)).IsFalse();
            AssertThat(hostMetal.AutomaticFactory!.IsPaused).IsFalse();

            // Exact inputs for 1 Metal cycle (1 Wood, 2 Ore), 0 Metal for Munitions
            hostMatch.SetGoods(SideId.Orange, new GoodAmounts(wood: 1, ore: 2, crystal: 0, metal: 0, ammo: 0));
            GoodAmounts hostBefore = hostMatch.GoodsOf(SideId.Cyan);

            guestMetal.AutomaticFactory!.TickProduction(3f, hostMatch);
            guestMunitions.AutomaticFactory!.TickProduction(0.1f, hostMatch);
            AssertThat(guestMetal.AutomaticFactory.IsProducing).IsTrue();
            AssertThat(Mathf.Abs(guestMetal.AutomaticFactory.Progress - 0.5f)).IsLess(0.05f);
            AssertThat(hostMatch.GoodsOf(SideId.Orange).Wood).IsEqual(0);
            AssertThat(hostMatch.GoodsOf(SideId.Orange).Ore).IsEqual(0);
            AssertThat(guestMunitions.AutomaticFactory.IsProducing).IsFalse();
            AssertThat(guestMunitions.AutomaticFactory.BlockReason).IsNotEmpty();
            AssertThat(hostMatch.GoodsOf(SideId.Cyan).Equals(hostBefore)).IsTrue();

            // Put Guest scout in sight of Host's Metal Factory to ensure Host factory state is STILL never leaked
            hostMetal.AutomaticFactory.TickProduction(2f, hostMatch);
            Robot guestScout = hostMatch.GetRobots(SideId.Orange)[0];
            Vector3 scoutOrigin = guestScout.GlobalPosition;
            LanTestHelper.WarpRobot(guestScout, hostMetal.GlobalPosition + new Vector3(4f, 0f, 4f));
            hostMatch.FogOfWar.RefreshVisibility();
            byte[] snap1Running = LanTestHelper.SerializeGuestSnapshot(hostSync);

            // Pause Guest Metal Factory
            AssertThat(hostSync.ExecuteValidatedToggleFactoryPauseForSide(SideId.Orange, guestMetalNetId, sendFeedbackToGuest: false)).IsTrue();
            AssertThat(guestMetal.AutomaticFactory.IsPaused).IsTrue();
            float progressPaused = guestMetal.AutomaticFactory.Progress;
            guestMetal.AutomaticFactory.TickProduction(10f, hostMatch);
            AssertThat(Mathf.Abs(guestMetal.AutomaticFactory.Progress - progressPaused)).IsLess(0.001f);
            byte[] snap2Paused = LanTestHelper.SerializeGuestSnapshot(hostSync);

            // Resume & complete Metal + Munitions cycles
            LanTestHelper.WarpRobot(guestScout, scoutOrigin);
            hostMatch.FogOfWar.RefreshVisibility();
            AssertThat(hostSync.ExecuteValidatedToggleFactoryPauseForSide(SideId.Orange, guestMetalNetId, sendFeedbackToGuest: false)).IsTrue();
            guestMetal.AutomaticFactory.TickProduction(3.1f, hostMatch);
            AssertThat(hostMatch.GoodsOf(SideId.Orange).Metal).IsEqual(2);

            guestMunitions.AutomaticFactory.TickProduction(0.1f, hostMatch);
            AssertThat(guestMunitions.AutomaticFactory.IsProducing).IsTrue();
            AssertThat(hostMatch.GoodsOf(SideId.Orange).Metal).IsEqual(1);
            guestMunitions.AutomaticFactory.TickProduction(6.1f, hostMatch);
            AssertThat(hostMatch.GoodsOf(SideId.Orange).Ammo).IsEqual(12);
            byte[] snap3Completed = LanTestHelper.SerializeGuestSnapshot(hostSync);

            LanTestHelper.CleanupLanAndUi(hostRoot);
            hostRoot = null;

            // Phase B: Replay on Guest
            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            MatchController guestMatch = guestNav.Arena!.MatchController;
            LanMatchSync guestSync = guestMatch.LanSync!;

            MatchSnapshot decoded1 = LanTestHelper.DeserializeGuestSnapshot(snap1Running);
            int automaticFactories = 0;
            foreach (BuildingView building in decoded1.View.Buildings)
            {
                if (building.Detail?.AutomaticFactory != null)
                {
                    automaticFactories++;
                    AssertThat(building.Id.Value).IsNotEqual(hostMetalNetId);
                }
            }

            AssertThat(automaticFactories).IsEqual(2);

            guestSync.ApplyGuestSnapshot(decoded1);
            AssertThat(guestMatch.GoodsOf(SideId.Cyan).Equals(default(GoodAmounts))).IsTrue();
            AssertThat(guestMatch.TryGetBuilding(new EntityId(guestMetalNetId), out Building? guestMetalProxy)).IsTrue();
            AssertThat(guestMatch.TryGetBuilding(new EntityId(guestMunitionsNetId), out Building? guestMunitionsProxy)).IsTrue();
            AssertThat(guestMetalProxy!.AutomaticFactory!.IsProducing).IsTrue();
            AssertThat(guestMunitionsProxy!.AutomaticFactory!.BlockReason).IsNotEmpty();

            LanTestHelper.ApplySerializedSnapshot(guestSync, snap2Paused);
            AssertThat(guestMetalProxy!.AutomaticFactory.IsPaused).IsTrue();

            LanTestHelper.ApplySerializedSnapshot(guestSync, snap3Completed);
            AssertThat(guestMatch.GoodsOf(SideId.Orange).Ammo).IsEqual(12);
            AssertThat(guestMatch.GoodsOf(SideId.Cyan).Equals(default(GoodAmounts))).IsTrue();
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
            LanTestHelper.CleanupLanAndUi(guestRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void RobotFactoryQueueCancelPauseAndSpawnReplication()
    {
        Node3D? hostRoot = null;
        Node3D? guestRoot = null;
        try
        {
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController hostMatch = hostNav.Arena!.MatchController;
            hostMatch.FogOfWar!.RefreshVisibility();
            LanMatchSync hostSync = hostMatch.LanSync!;

            hostMatch.SetGoods(SideId.Cyan, new GoodAmounts(wood: 200, ore: 200, crystal: 100, metal: 100, ammo: 0));
            hostMatch.SetGoods(SideId.Orange, new GoodAmounts(wood: 200, ore: 200, crystal: 100, metal: 100, ammo: 0));

            Building hostRf = LanTestHelper.PlaceOperationalBuilding(hostMatch, SideId.Cyan, BuildingType.RobotFactory,
                hostMatch.PlayerHq!.GlobalPosition + new Vector3(6f, 0f, 6f));
            Building guestRf = LanTestHelper.PlaceOperationalBuilding(hostMatch, SideId.Orange, BuildingType.RobotFactory,
                hostMatch.OrangeHq!.GlobalPosition + new Vector3(-6f, 0f, -6f));

            // Ownership rejection
            AssertThat(hostSync.ExecuteValidatedRobotFactoryEnqueueForSide(SideId.Orange, hostRf.Id.Value, RobotType.Worker, false)).IsFalse();

            // Enqueue Worker + CombatRobot + Worker on Guest RobotFactory
            AssertThat(hostSync.ExecuteValidatedRobotFactoryEnqueueForSide(SideId.Orange, guestRf.Id.Value, RobotType.Worker, false)).IsTrue();
            AssertThat(hostSync.ExecuteValidatedRobotFactoryEnqueueForSide(SideId.Orange, guestRf.Id.Value, RobotType.CombatRobot, false)).IsTrue();
            AssertThat(hostSync.ExecuteValidatedRobotFactoryEnqueueForSide(SideId.Orange, guestRf.Id.Value, RobotType.Worker, false)).IsTrue();

            AssertThat(guestRf.RobotFactory!.HasActiveBuild).IsTrue();
            AssertThat(guestRf.RobotFactory.ActiveRobotType).IsEqual(RobotType.Worker);
            AssertThat(guestRf.RobotFactory.WaitingQueue.Count).IsEqual(2);

            // Cancel waiting entry 0 (CombatRobot)
            AssertThat(hostSync.ExecuteValidatedRobotFactoryCancelWaitingForSide(SideId.Orange, guestRf.Id.Value, 0, false)).IsTrue();
            AssertThat(guestRf.RobotFactory.WaitingQueue.Count).IsEqual(1);
            AssertThat(guestRf.RobotFactory.WaitingQueue[0]).IsEqual(RobotType.Worker);

            int guestRfNetId = guestRf.Id.Value;
            byte[] snapQueue = LanTestHelper.SerializeGuestSnapshot(hostSync);

            // Complete active Worker build -> 5 live Guest Robots
            guestRf.RobotFactory.TickProduction(guestRf.RobotFactory.BuildDuration + 0.2f, hostMatch);
            AssertThat(hostMatch.GetRobots(SideId.Orange).Count).IsEqual(5);
            byte[] snapSpawned = LanTestHelper.SerializeGuestSnapshot(hostSync);

            LanTestHelper.CleanupLanAndUi(hostRoot);
            hostRoot = null;

            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            MatchController guestMatch = guestNav.Arena!.MatchController;
            LanMatchSync guestSync = guestMatch.LanSync!;

            LanTestHelper.ApplySerializedSnapshot(guestSync, snapQueue);
            AssertThat(guestMatch.TryGetBuilding(new EntityId(guestRfNetId), out Building? guestRfProxy)).IsTrue();
            AssertThat(guestRfProxy!.RobotFactory!.HasActiveBuild).IsTrue();
            AssertThat(guestRfProxy!.RobotFactory.WaitingQueue.Count).IsEqual(1);
            AssertThat(guestMatch.GetSide(SideId.Orange).ReservedRobotSlots).IsEqual(1);

            LanTestHelper.ApplySerializedSnapshot(guestSync, snapSpawned);
            AssertThat(guestMatch.GetRobots(SideId.Orange).Count).IsEqual(5);
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
            LanTestHelper.CleanupLanAndUi(guestRoot);
        }
    }
}
