using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Robots;
using NexusClash.Tests.Shared;
using NexusClash.Tests.Systems.Replays;
using NexusClash.Ui.Screens;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Ui.Screens;

/// <summary>
/// The F3 debug menu's tools are orders for the local Side that the Solo Replay records, and a
/// Replay being played takes no orders at all.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class MatchDebugMenuTests
{
    [TestCase]
    public void TheDebugToolsGiveOrdersForTheLocalSideThatTheReplayRecords()
    {
        NavSceneRoot nav = UiTestHelper.CreateMatchScene(out Node3D host);
        MatchDebugMenu menu = MatchDebugMenu.Instantiate();
        try
        {
            MatchController match = nav.MatchController;
            match.SetBotEnabled(false);
            host.AddChild(menu);
            menu.Open(match);
            int robotsBefore = RobotsOf(match);

            menu.OnSpawnCombatRobotPressed();
            menu.OnAddGoodsPressed();
            menu.OnExploreMapPressed();

            AssertThat(RobotsOf(match)).IsEqual(robotsBefore + 1);
            List<MatchOrderKind> recorded = new();
            foreach (AppliedOrder applied in match.Recorder!.Orders)
            {
                AssertThat(applied.Order.Side).IsEqual(match.LocalSide);
                recorded.Add(applied.Order.Kind);
            }

            AssertThat(recorded).ContainsExactly(MatchOrderKind.DebugSpawnRobot, MatchOrderKind.DebugAddGoods, MatchOrderKind.DebugExploreMap);
        }
        finally
        {
            menu.QueueFree();
            UiTestHelper.CleanupUiSingletonsAndHost(host);
        }
    }

    [TestCase(Timeout = 120000)]
    public async Task AReplayBeingPlayedRefusesEveryOrderAndTheDebugTools()
    {
        Replay replay = await ReplayTestMatches.RecordAsync(ReplayTestMatches.BotDuel(1_292_026), seconds: 3);
        bool inspected = false;

        await ReplayTestMatches.PlayAsync(replay, inspect: nav =>
        {
            MatchController match = nav.MatchController;
            OrderOutcome? answer = null;
            match.Submit(MatchOrder.Surrender(SideId.Cyan), outcome => answer = outcome);

            AssertThat(answer.HasValue).IsTrue();
            AssertThat(answer!.Value.Rejection).IsEqual(OrderRejection.InvalidOrder);
            AssertThat(match.AllowsDebugOrders).IsFalse();
            AssertThat(match.GiveDebugOrder(MatchOrder.DebugAddGoods(SideId.Cyan, 50)).HasValue).IsFalse();
            inspected = true;
        });

        AssertThat(inspected).IsTrue();
    }

    private static int RobotsOf(MatchController match)
    {
        int count = 0;
        foreach (RobotState robot in match.Simulation!.Robots)
        {
            if (robot.IsAlive && robot.Side == match.LocalSide)
            {
                count++;
            }
        }

        return count;
    }
}
