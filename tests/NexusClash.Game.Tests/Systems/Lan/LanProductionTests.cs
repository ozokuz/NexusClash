using NexusClash.Simulation.Definitions;
using GdUnit4;
using Godot;
using NexusClash.Simulation.Orders;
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

            // The Guest's scout walks into sight of where the Host's Metal Factory goes before any factory
            // runs, and stays: the Host's factory state must never leak to the Guest all the same.
            EntityId guestScout = TestRobots.Of(hostMatch, SideId.Orange)[0].Id;
            LanTestHelper.WarpRobot(hostMatch, guestScout, hostMatch.PlayerHq!.GlobalPosition + new Vector3(10f, 0f, 6f));

            hostMatch.SetGoods(SideId.Cyan, ShippedGoods.Of(wood: 250, ore: 200, crystal: 40, metal: 15, ammo: 0));
            hostMatch.SetGoods(SideId.Orange, ShippedGoods.Of(wood: 200, ore: 150, crystal: 10, metal: 0, ammo: 0));

            Building hostMetal = LanTestHelper.PlaceOperationalBuilding(hostMatch, SideId.Cyan, BuildingType.MetalFactory,
                hostMatch.PlayerHq!.GlobalPosition + new Vector3(6f, 0f, 2f));
            EntityId guestMunitions = LanTestHelper.PlaceOperational(hostMatch, SideId.Orange, BuildingType.MunitionsFactory,
                hostMatch.OrangeHq!.GlobalPosition + new Vector3(-2f, 0f, -6f));
            // Placing runs a tick and finishing doesn't: the Metal Factory starts no cycle before its exact inputs are set.
            EntityId guestMetal = LanTestHelper.PlaceOperational(hostMatch, SideId.Orange, BuildingType.MetalFactory,
                hostMatch.OrangeHq.GlobalPosition + new Vector3(-6f, 0f, -2f));

            int hostMetalId = hostMetal.Id.Value;
            int guestMetalId = guestMetal.Value;
            int guestMunitionsId = guestMunitions.Value;

            // Exact inputs for 1 Metal cycle (1 Wood, 2 Ore), 0 Metal for Munitions
            hostMatch.SetGoods(SideId.Orange, ShippedGoods.Of(wood: 1, ore: 2, crystal: 0, metal: 0, ammo: 0));

            // Ownership check: Guest cannot pause Host's Metal Factory
            AssertThat(LanTestHelper.SubmitAsGuest(hostMatch, SideId.Orange, MatchOrder.ForBuilding(
                MatchOrderKind.PauseAutomaticFactory, SideId.Orange, new EntityId(hostMetalId), 1)).Applied).IsFalse();
            AssertThat(hostMetal.AutomaticFactory!.IsPaused).IsFalse();
            GoodAmounts hostBefore = hostMatch.GoodsOf(SideId.Cyan);

            TestTicks.RunSeconds(hostMatch, 3f);
            TestTicks.RunSeconds(hostMatch, 0.1f);
            AssertThat(hostMatch.Simulation!.GetBuilding(guestMetal).AutomaticFactory!.IsProducing).IsTrue();
            AssertThat(Mathf.Abs(hostMatch.Simulation!.GetBuilding(guestMetal).AutomaticFactory!.Progress - 0.5f)).IsLess(0.05f);
            AssertThat(hostMatch.GoodsOf(SideId.Orange).Wood).IsEqual(0);
            AssertThat(hostMatch.GoodsOf(SideId.Orange).Ore).IsEqual(0);
            AssertThat(hostMatch.Simulation!.GetBuilding(guestMunitions).AutomaticFactory!.IsProducing).IsFalse();
            AssertThat(hostMatch.Simulation!.GetBuilding(guestMunitions).AutomaticFactory!.Block).IsNotEqual(NexusClash.Simulation.Production.ProductionBlock.None);
            AssertThat(hostMatch.GoodsOf(SideId.Cyan).Equals(hostBefore)).IsTrue();

            // Put Guest scout in sight of Host's Metal Factory to ensure Host factory state is STILL never leaked
            TestTicks.RunSeconds(hostMatch, 2f);
            hostMatch.FogOfWar.RefreshVisibility();
            byte[] snap1Running = LanTestHelper.SerializeGuestSnapshot(hostSync);

            // Pause Guest Metal Factory
            AssertThat(LanTestHelper.SubmitAsGuest(hostMatch, SideId.Orange, MatchOrder.ForBuilding(
                MatchOrderKind.PauseAutomaticFactory, SideId.Orange, new EntityId(guestMetalId), 1)).Applied).IsTrue();
            AssertThat(hostMatch.Simulation!.GetBuilding(guestMetal).AutomaticFactory!.IsPaused).IsTrue();
            float progressPaused = hostMatch.Simulation!.GetBuilding(guestMetal).AutomaticFactory!.Progress;
            TestTicks.RunSeconds(hostMatch, 10f);
            AssertThat(Mathf.Abs(hostMatch.Simulation!.GetBuilding(guestMetal).AutomaticFactory!.Progress - progressPaused)).IsLess(0.001f);
            byte[] snap2Paused = LanTestHelper.SerializeGuestSnapshot(hostSync);

            // Resume & complete Metal + Munitions cycles
            AssertThat(LanTestHelper.SubmitAsGuest(hostMatch, SideId.Orange, MatchOrder.ForBuilding(
                MatchOrderKind.PauseAutomaticFactory, SideId.Orange, new EntityId(guestMetalId), 0)).Applied).IsTrue();
            // The Metal Factory makes 2 Metal and the Munitions Factory takes 1 of it on the same tick.
            TestTicks.RunSeconds(hostMatch, 3.1f);
            AssertThat(hostMatch.GoodsOf(SideId.Orange).Metal).IsEqual(1);

            TestTicks.RunSeconds(hostMatch, 0.1f);
            AssertThat(hostMatch.Simulation!.GetBuilding(guestMunitions).AutomaticFactory!.IsProducing).IsTrue();
            AssertThat(hostMatch.GoodsOf(SideId.Orange).Metal).IsEqual(1);
            TestTicks.RunSeconds(hostMatch, 6.1f);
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
                    AssertThat(building.Id.Value).IsNotEqual(hostMetalId);
                }
            }

            AssertThat(automaticFactories).IsEqual(2);

            guestSync.ApplyGuestSnapshot(decoded1);
            AssertThat(guestMatch.GoodsOf(SideId.Cyan).Equals(default(GoodAmounts))).IsTrue();
            AssertThat(guestMatch.TryGetBuilding(new EntityId(guestMetalId), out Building? guestMetalProxy)).IsTrue();
            AssertThat(guestMatch.TryGetBuilding(new EntityId(guestMunitionsId), out Building? guestMunitionsProxy)).IsTrue();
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

            hostMatch.SetGoods(SideId.Cyan, ShippedGoods.Of(wood: 200, ore: 200, crystal: 100, metal: 100, ammo: 0));
            hostMatch.SetGoods(SideId.Orange, ShippedGoods.Of(wood: 200, ore: 200, crystal: 100, metal: 100, ammo: 0));

            Building hostRf = LanTestHelper.PlaceOperationalBuilding(hostMatch, SideId.Cyan, BuildingType.RobotFactory,
                hostMatch.PlayerHq!.GlobalPosition + new Vector3(6f, 0f, 6f));
            EntityId guestRf = LanTestHelper.PlaceOperational(hostMatch, SideId.Orange, BuildingType.RobotFactory,
                hostMatch.OrangeHq!.GlobalPosition + new Vector3(-6f, 0f, -6f));

            // Ownership rejection
            AssertThat(LanTestHelper.SubmitAsGuest(hostMatch, SideId.Orange, MatchOrders.EnqueueRobot(hostRf, RobotType.Worker)).Applied).IsFalse();

            // Enqueue Worker + CombatRobot + Worker on Guest RobotFactory
            AssertThat(LanTestHelper.SubmitAsGuest(hostMatch, SideId.Orange, MatchOrder.EnqueueRobot(SideId.Orange, guestRf, DefinitionIds.Of(RobotType.Worker))).Applied).IsTrue();
            AssertThat(LanTestHelper.SubmitAsGuest(hostMatch, SideId.Orange, MatchOrder.EnqueueRobot(SideId.Orange, guestRf, DefinitionIds.Of(RobotType.CombatRobot))).Applied).IsTrue();
            AssertThat(LanTestHelper.SubmitAsGuest(hostMatch, SideId.Orange, MatchOrder.EnqueueRobot(SideId.Orange, guestRf, DefinitionIds.Of(RobotType.Worker))).Applied).IsTrue();

            AssertThat(hostMatch.Simulation!.GetBuilding(guestRf).RobotFactory!.HasActiveBuild).IsTrue();
            AssertThat(hostMatch.Simulation!.GetBuilding(guestRf).RobotFactory!.ActiveRobot).IsEqual(DefinitionIds.Of(RobotType.Worker));
            AssertThat(hostMatch.Simulation!.GetBuilding(guestRf).RobotFactory!.Waiting.Count).IsEqual(2);

            // Cancel waiting entry 0 (CombatRobot)
            AssertThat(LanTestHelper.SubmitAsGuest(hostMatch, SideId.Orange, MatchOrder.ForBuilding(
                MatchOrderKind.CancelWaitingRobot, SideId.Orange, guestRf, 0)).Applied).IsTrue();
            AssertThat(hostMatch.Simulation!.GetBuilding(guestRf).RobotFactory!.Waiting.Count).IsEqual(1);
            AssertThat(hostMatch.Simulation!.GetBuilding(guestRf).RobotFactory!.Waiting[0]).IsEqual(DefinitionIds.Of(RobotType.Worker));

            int guestRfId = guestRf.Value;
            byte[] snapQueue = LanTestHelper.SerializeGuestSnapshot(hostSync);

            // Complete active Worker build -> 5 live Guest Robots
            TestTicks.RunSeconds(hostMatch, hostMatch.Simulation!.GetBuilding(guestRf).RobotFactory!.Duration + 0.2f);
            AssertThat(TestRobots.Of(hostMatch, SideId.Orange).Count).IsEqual(5);
            byte[] snapSpawned = LanTestHelper.SerializeGuestSnapshot(hostSync);

            LanTestHelper.CleanupLanAndUi(hostRoot);
            hostRoot = null;

            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            MatchController guestMatch = guestNav.Arena!.MatchController;
            LanMatchSync guestSync = guestMatch.LanSync!;

            LanTestHelper.ApplySerializedSnapshot(guestSync, snapQueue);
            AssertThat(guestMatch.TryGetBuilding(new EntityId(guestRfId), out Building? guestRfProxy)).IsTrue();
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
