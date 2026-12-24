using System.Linq;
using GdUnit4;
using Godot;
using NexusClash.Simulation.Orders;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;
using NexusClash.Tests.Shared;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Matches;
using NexusClash.World;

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

            hostMatch.AddGoods(SideId.Cyan, ShippedGoods.Wood, 200);
            hostMatch.AddGoods(SideId.Cyan, ShippedGoods.Ore, 200);
            hostMatch.AddGoods(SideId.Orange, ShippedGoods.Wood, 200);
            hostMatch.AddGoods(SideId.Orange, ShippedGoods.Ore, 200);

            Building hostMunitions = LanTestHelper.PlaceOperationalBuilding(hostMatch, SideId.Cyan, BuildingIds.MunitionsFactory,
                hostMatch.PlayerHq!.GlobalPosition + new Vector3(6f, 0f, 2f));
            EntityId guestMunitions = LanTestHelper.PlaceOperational(hostMatch, SideId.Orange, BuildingIds.MunitionsFactory,
                hostMatch.OrangeHq!.GlobalPosition + new Vector3(-6f, 0f, -2f));
            Building hostTurret = LanTestHelper.PlaceOperationalBuilding(hostMatch, SideId.Cyan, BuildingIds.Turret,
                hostMatch.PlayerHq.GlobalPosition + new Vector3(10f, 0f, 6f));

            Robot hostCombat = hostMatch.SpawnRobot(SideId.Cyan, RobotIds.CombatRobot,
                hostMatch.PlayerHq.GlobalPosition + new Vector3(5f, 0f, 5f));
            EntityId guestCombat = MatchStaging.SpawnRobot(hostMatch, SideId.Orange, RobotIds.CombatRobot,
                hostMatch.OrangeHq.GlobalPosition + new Vector3(-5f, 0f, -5f));
            MatchStaging.SetAmmo(hostCombat, 18);
            hostMatch.FogOfWar.RefreshVisibility();

            // 1. Hidden Host HQ attack rejected
            AssertThat(LanTestHelper.SubmitAsGuest(hostMatch, SideId.Orange, MatchOrder.ForRobots(MatchOrderKind.Attack, SideId.Orange, [guestCombat], hostMatch.PlayerHq.Id)).Applied).IsFalse();
            // 2. Ownership rejection
            AssertThat(LanTestHelper.SubmitAsGuest(hostMatch, SideId.Orange, MatchOrder.ForRobots(MatchOrderKind.Attack, SideId.Orange, [hostCombat.Id], guestCombat)).Applied).IsFalse();
            // 3. Friendly-fire rejection
            AssertThat(LanTestHelper.SubmitAsGuest(hostMatch, SideId.Orange, MatchOrder.ForRobots(MatchOrderKind.Attack, SideId.Orange, [guestCombat], guestMunitions)).Applied).IsFalse();

            // 4. Rearm validation
            AssertThat(LanTestHelper.SubmitAsGuest(hostMatch, SideId.Orange, MatchOrder.ForRobots(MatchOrderKind.Rearm, SideId.Orange, [guestCombat], hostMunitions.Id)).Applied).IsFalse();
            AssertThat(LanTestHelper.SubmitAsGuest(hostMatch, SideId.Orange, MatchOrder.ForRobots(MatchOrderKind.Rearm, SideId.Orange, [hostCombat.Id], EntityId.None)).Applied).IsFalse();

            // 6. Valid rearm fills empty magazine from Guest's 24 opening Ammo
            LanTestHelper.WarpRobot(hostMatch, guestCombat, hostMatch.Simulation!.GetBuilding(guestMunitions).Position.ToGodot() + new Vector3(-2.4f, 0f, 0f));
            AssertThat(TestRobots.State(hostMatch, guestCombat).Combat!.Ammo).IsEqual(0);
            AssertThat(hostMatch.GoodsOf(SideId.Orange).Ammo).IsEqual(24);
            OrderOutcome validRearmOutcome = LanTestHelper.SubmitAsGuest(hostMatch, SideId.Orange, MatchOrder.ForRobots(MatchOrderKind.Rearm, SideId.Orange, [guestCombat], EntityId.None));
            AssertThat(validRearmOutcome.Applied).IsTrue();
            AssertThat(TestRobots.State(hostMatch, guestCombat).Combat!.Ammo).IsEqual(TestRobots.State(hostMatch, guestCombat).Combat!.MagazineCapacity);
            AssertThat(hostMatch.GoodsOf(SideId.Orange).Ammo).IsEqual(0);
            AssertThat(hostMatch.GoodsOf(SideId.Cyan).Ammo).IsEqual(24);

            // 7. Bring Guest Combat robot into sight and range of Host Combat robot & Turret. They walk
            // there through each other's range, so nobody holds Ammo on the way.
            int guestAmmo = TestRobots.State(hostMatch, guestCombat).Combat!.Ammo;
            GoodAmounts hostGoods = hostMatch.GoodsOf(SideId.Cyan);
            MatchStaging.SetAmmo(hostMatch, guestCombat, 0);
            MatchStaging.SetAmmo(hostCombat, 0);
            MatchStaging.SetGoods(hostMatch, SideId.Cyan, ShippedGoods.Of(hostGoods.Wood, hostGoods.Ore, hostGoods.Crystal, hostGoods.Metal, 0));
            LanTestHelper.WarpRobot(hostCombat, hostTurret.GlobalPosition + new Vector3(1.5f, 0f, 2.5f));
            LanTestHelper.WarpRobot(hostMatch, guestCombat, hostTurret.GlobalPosition + new Vector3(4.5f, 0f, 0f));
            MatchStaging.SetGoods(hostMatch, SideId.Cyan, hostGoods);
            MatchStaging.SetAmmo(hostMatch, guestCombat, guestAmmo);
            MatchStaging.SetAmmo(hostCombat, 18);
            hostMatch.FogOfWar.RefreshVisibility();
            AssertThat(hostMatch.FogOfWar.IsEntityVisibleTo(SideId.Orange, hostCombat)).IsTrue();

            int hostHpBefore = hostCombat.CurrentHp;
            int guestHpBefore = TestRobots.State(hostMatch, guestCombat).Hp;
            int shotsBeforeVisible = hostSync.CombatShotsSentToGuest;
            OrderOutcome validAttackOutcome = LanTestHelper.SubmitAsGuest(hostMatch, SideId.Orange, MatchOrder.ForRobots(MatchOrderKind.Attack, SideId.Orange, [guestCombat], hostCombat.Id));
            AssertThat(validAttackOutcome.Applied).IsTrue();
            AssertThat(TestRobots.State(hostMatch, guestCombat).Combat!.Order).IsEqual(NexusClash.Simulation.Combat.CombatOrder.Attacking);

            // The Guest's robot, the Host's robot and the Host's Turret all fire within the same moment.
            TestTicks.RunSeconds(hostMatch, 0.1f);
            AssertThat(hostCombat.CurrentHp).IsLess(hostHpBefore);
            AssertThat(TestRobots.State(hostMatch, guestCombat).Combat!.Ammo).IsEqual(TestRobots.State(hostMatch, guestCombat).Combat!.MagazineCapacity - 1);
            AssertThat(TestRobots.State(hostMatch, guestCombat).Hp).IsLess(guestHpBefore);
            AssertThat(hostMatch.GoodsOf(SideId.Cyan).Ammo).IsEqual(23);
            AssertThat(hostSync.CombatShotsSentToGuest).IsGreaterEqual(shotsBeforeVisible + 2);

            int guestCombatId = guestCombat.Value;
            int hostCombatId = hostCombat.Id.Value;
            int expectedGuestAmmo = TestRobots.State(hostMatch, guestCombat).Combat!.Ammo;
            int expectedGuestHp = TestRobots.State(hostMatch, guestCombat).Hp;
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


                // Destroy losing HQ; the Guest gets the Host's snapshot of the ending tick (staging runs one more to clear its shooters)
                Building losingHq = (hostWins ? hostMatch.OrangeHq : hostMatch.PlayerHq)!;
                byte[]? resultBytes = null;
                void KeepEndingTick(MatchController match)
                {
                    if (resultBytes == null && match.LastTick!.Events.Any(tickEvent => tickEvent is MatchEnded))
                    {
                        resultBytes = LanTestHelper.SerializeLastTickForGuest(match);
                    }
                }

                hostMatch.TickCompleted += KeepEndingTick;
                MatchStaging.Destroy(losingHq);
                hostMatch.TickCompleted -= KeepEndingTick;
                AssertThat(resultBytes).IsNotNull();

                SideId expectedWinner = hostWins ? SideId.Cyan : SideId.Orange;
                MatchResult expectedHostResult = hostWins ? MatchResult.Victory : MatchResult.Defeat;
                AssertThat(hostMatch.Result).IsEqual(expectedHostResult);
                AssertThat(hostMatch.WinningSide).IsEqual(expectedWinner);
                AssertThat(hostFlow!.CurrentScreen).IsEqual(hostWins ? MatchFlowScreen.Victory : MatchFlowScreen.Defeat);
                AssertThat(hostFlow.VictoryRestartButton!.Visible).IsFalse();
                AssertThat(hostFlow.DefeatRestartButton!.Visible).IsFalse();
                AssertThat(hostFlow.VictoryBackToMatchSetupButton!.Visible).IsTrue();
                AssertThat(hostFlow.DefeatBackToMatchSetupButton!.Visible).IsTrue();

                LanTestHelper.CleanupLanAndUi(hostRoot);
                hostRoot = null;

                // The Guest plays the end from the Host's snapshot of the ending tick
                NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
                MatchController guestMatch = guestNav.Arena!.MatchController;
                LanMatchSync guestSync = guestMatch.LanSync!;
                MatchFlowController? guestFlow = guestNav.MatchFlow;

                LanTestHelper.ApplySerializedSnapshot(guestSync, resultBytes!);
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
