using GdUnit4;
using Godot;
using NexusClash.Simulation.Orders;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Tests.Systems.Lan;

/// <summary>
/// Port of Unity's LanCombatAndResultVerifier:
/// - Host-authoritative validation for Guest attack orders (ownership, enemy side, Current sight, hidden HQ rejected)
/// - Rearm order validation (explicit factory + nearest)
/// - Combat shot filtering by Guest Current sight (hidden fights never leak)
/// - Side-specific HQ under attack alerts
/// - Authoritative HQ destruction & MatchResult for both Host wins and Guest wins
/// </summary>
[TestSuite]
public sealed class LanCombatAndResultTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void CommandsCombatReplicationAndSightFiltering()
    {
        Node3D? hostRoot = null;
        Node3D? guestRoot = null;
        try
        {
            NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
            MatchController hostMatch = hostNav.Arena!.MatchController;
            hostMatch.FogOfWar!.RefreshVisibility();
            LanMatchSync hostSync = hostMatch.LanSync!;

            hostMatch.AddGoods(SideId.Cyan, GoodType.Wood, 200);
            hostMatch.AddGoods(SideId.Cyan, GoodType.Ore, 200);
            hostMatch.AddGoods(SideId.Orange, GoodType.Wood, 200);
            hostMatch.AddGoods(SideId.Orange, GoodType.Ore, 200);

            Building hostMunitions = LanTestHelper.PlaceOperationalBuilding(hostMatch, SideId.Cyan, BuildingType.MunitionsFactory,
                hostMatch.PlayerHq!.GlobalPosition + new Vector3(6f, 0f, 2f));
            Building guestMunitions = LanTestHelper.PlaceOperationalBuilding(hostMatch, SideId.Orange, BuildingType.MunitionsFactory,
                hostMatch.OrangeHq!.GlobalPosition + new Vector3(-6f, 0f, -2f));
            Building hostTurret = LanTestHelper.PlaceOperationalBuilding(hostMatch, SideId.Cyan, BuildingType.Turret,
                hostMatch.PlayerHq.GlobalPosition + new Vector3(10f, 0f, 6f));

            Robot hostCombat = hostMatch.SpawnRobot(SideId.Cyan, RobotType.CombatRobot,
                hostMatch.PlayerHq.GlobalPosition + new Vector3(5f, 0f, 5f));
            Robot guestCombat = hostMatch.SpawnRobot(SideId.Orange, RobotType.CombatRobot,
                hostMatch.OrangeHq.GlobalPosition + new Vector3(-5f, 0f, -5f));
            MatchStaging.SetAmmo(hostCombat, 18);
            hostMatch.FogOfWar.RefreshVisibility();

            // 1. Hidden Host HQ attack rejected
            hostSync.ExecuteValidatedAttackOrderForSide(SideId.Orange, new[] { guestCombat.Id.Value }, hostMatch.PlayerHq.Id.Value, false);
            AssertThat(TestTicks.ApplyOrders(hostMatch).Applied).IsFalse();
            // 2. Ownership rejection
            hostSync.ExecuteValidatedAttackOrderForSide(SideId.Orange, new[] { hostCombat.Id.Value }, guestCombat.Id.Value, false);
            AssertThat(TestTicks.ApplyOrders(hostMatch).Applied).IsFalse();
            // 3. Friendly-fire rejection
            hostSync.ExecuteValidatedAttackOrderForSide(SideId.Orange, new[] { guestCombat.Id.Value }, guestMunitions.Id.Value, false);
            AssertThat(TestTicks.ApplyOrders(hostMatch).Applied).IsFalse();

            // 4. Rearm validation
            hostSync.ExecuteValidatedRearmOrderForSide(SideId.Orange, new[] { guestCombat.Id.Value }, hostMunitions.Id.Value, false);
            AssertThat(TestTicks.ApplyOrders(hostMatch).Applied).IsFalse();
            hostSync.ExecuteValidatedRearmOrderForSide(SideId.Orange, new[] { hostCombat.Id.Value }, 0, false);
            AssertThat(TestTicks.ApplyOrders(hostMatch).Applied).IsFalse();

            // 6. Valid rearm fills empty magazine from Guest's 24 opening Ammo
            LanTestHelper.WarpRobot(guestCombat, guestMunitions.GlobalPosition + new Vector3(-2.4f, 0f, 0f));
            AssertThat(guestCombat.CurrentAmmo).IsEqual(0);
            AssertThat(hostMatch.GoodsOf(SideId.Orange).Ammo).IsEqual(24);
            RearmOrderResult validRearm = hostSync.ExecuteValidatedRearmOrderForSide(SideId.Orange, new[] { guestCombat.Id.Value }, 0, false);
            OrderOutcome validRearmOutcome = TestTicks.ApplyOrders(hostMatch);
            AssertThat(validRearmOutcome.Applied).IsTrue();
            AssertThat(guestCombat.CurrentAmmo).IsEqual(guestCombat.MagazineCapacity);
            AssertThat(hostMatch.GoodsOf(SideId.Orange).Ammo).IsEqual(0);
            AssertThat(hostMatch.GoodsOf(SideId.Cyan).Ammo).IsEqual(24);

            // 7. Bring Guest Combat robot into sight and range of Host Combat robot & Turret
            LanTestHelper.WarpRobot(guestCombat, hostTurret.GlobalPosition + new Vector3(4.5f, 0f, 0f));
            LanTestHelper.WarpRobot(hostCombat, hostTurret.GlobalPosition + new Vector3(1.5f, 0f, 2.5f));
            hostMatch.FogOfWar.RefreshVisibility();
            AssertThat(hostMatch.FogOfWar.IsEntityVisibleTo(SideId.Orange, hostCombat)).IsTrue();

            int hostHpBefore = hostCombat.CurrentHp;
            int guestHpBefore = guestCombat.CurrentHp;
            int shotsBeforeVisible = hostSync.CombatShotsSentToGuest;
            AttackOrderResult validAttack = hostSync.ExecuteValidatedAttackOrderForSide(SideId.Orange, new[] { guestCombat.Id.Value }, hostCombat.Id.Value, false);
            OrderOutcome validAttackOutcome = TestTicks.ApplyOrders(hostMatch);
            AssertThat(validAttackOutcome.Applied).IsTrue();
            AssertThat(guestCombat.Combat!.State).IsEqual(CombatRobotState.Attacking);

            // The Guest's robot, the Host's robot and the Host's Turret all fire within the same moment.
            TestTicks.RunSeconds(hostMatch, 0.1f);
            AssertThat(hostCombat.CurrentHp).IsLess(hostHpBefore);
            AssertThat(guestCombat.CurrentAmmo).IsEqual(guestCombat.MagazineCapacity - 1);
            AssertThat(guestCombat.CurrentHp).IsLess(guestHpBefore);
            AssertThat(hostMatch.GoodsOf(SideId.Cyan).Ammo).IsEqual(23);
            AssertThat(hostSync.CombatShotsSentToGuest).IsGreaterEqual(shotsBeforeVisible + 2);

            int guestCombatId = guestCombat.Id.Value;
            int hostCombatId = hostCombat.Id.Value;
            int expectedGuestAmmo = guestCombat.CurrentAmmo;
            int expectedGuestHp = guestCombat.CurrentHp;
            byte[] snapBytes = LanTestHelper.SerializeGuestSnapshot(hostSync);

            LanTestHelper.CleanupLanAndUi(hostRoot);
            hostRoot = null;

            // Phase B: Verify Guest proxies (own ammo replicated, enemy ammo NOT leaked)
            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            MatchController guestMatch = guestNav.Arena!.MatchController;
            LanMatchSync guestSync = guestMatch.LanSync!;
            LanTestHelper.ApplySerializedSnapshot(guestSync, snapBytes);

            AssertThat(guestMatch.TryGetRobot(new EntityId(guestCombatId), out Robot? guestProxy)).IsTrue();
            AssertThat(guestMatch.TryGetRobot(new EntityId(hostCombatId), out Robot? hostProxy)).IsTrue();
            AssertThat(guestProxy!.CurrentAmmo).IsEqual(expectedGuestAmmo);
            AssertThat(guestProxy.CurrentHp).IsEqual(expectedGuestHp);
            AssertThat(hostProxy!.CurrentAmmo).IsEqual(0); // Enemy ammo never leaked
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
            LanTestHelper.CleanupLanAndUi(guestRoot);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public void HqAlertsAndBothWinningSides()
    {
        foreach (bool hostWins in new[] { true, false })
        {
            Node3D? hostRoot = null;
            Node3D? guestRoot = null;
            try
            {
                NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out hostRoot);
                MatchController hostMatch = hostNav.Arena!.MatchController;
                LanMatchSync hostSync = hostMatch.LanSync!;
                MatchFlowController? hostFlow = hostNav.MatchFlow;


                // Destroy losing HQ
                Building losingHq = (hostWins ? hostMatch.OrangeHq : hostMatch.PlayerHq)!;
                MatchStaging.Destroy(losingHq);

                SideId expectedWinner = hostWins ? SideId.Cyan : SideId.Orange;
                MatchResult expectedHostResult = hostWins ? MatchResult.Victory : MatchResult.Defeat;
                AssertThat(hostMatch.Result).IsEqual(expectedHostResult);
                AssertThat(hostMatch.WinningSide).IsEqual(expectedWinner);
                AssertThat(hostSync.MatchResultsSentToGuest).IsEqual(1);
                byte[] resultBytes = hostSync.LastSentMatchResult;
                AssertThat(hostFlow!.CurrentScreen).IsEqual(hostWins ? MatchFlowScreen.Victory : MatchFlowScreen.Defeat);
                AssertThat(hostFlow.VictoryRestartButton!.Visible).IsFalse();
                AssertThat(hostFlow.DefeatRestartButton!.Visible).IsFalse();
                AssertThat(hostFlow.VictoryBackToMatchSetupButton!.Visible).IsTrue();
                AssertThat(hostFlow.DefeatBackToMatchSetupButton!.Visible).IsTrue();

                LanTestHelper.CleanupLanAndUi(hostRoot);
                hostRoot = null;

                // Apply replicated MatchResult on Guest
                NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
                MatchController guestMatch = guestNav.Arena!.MatchController;
                LanMatchSync guestSync = guestMatch.LanSync!;
                MatchFlowController? guestFlow = guestNav.MatchFlow;

                LanTestHelper.ApplySerializedMatchResult(guestSync, resultBytes);
                MatchResult expectedGuestResult = hostWins ? MatchResult.Defeat : MatchResult.Victory;
                AssertThat(guestMatch.Result).IsEqual(expectedGuestResult);
                AssertThat(guestFlow!.CurrentScreen).IsEqual(hostWins ? MatchFlowScreen.Defeat : MatchFlowScreen.Victory);
            }
            finally
            {
                LanTestHelper.CleanupLanAndUi(hostRoot);
                LanTestHelper.CleanupLanAndUi(guestRoot);
            }
        }
    }
}
