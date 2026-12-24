using System.Collections.Generic;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Tools;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Simulation.Robots;
using NexusClash.Systems.Lan;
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
        var menu = MatchDebugMenu.Instantiate();
        try
        {
            MatchController match = nav.MatchController;
            match.SetBotEnabled(false);
            host.AddChild(menu);
            menu.Open(match);
            int robotsBefore = RobotsOf(match);

            menu.SpawnRobot(RobotIds.CombatRobot);
            menu.OnAddGoodsPressed();
            menu.OnExploreMapPressed();

            AssertThat(RobotsOf(match)).IsEqual(robotsBefore + 1);
            EntityId spawned = NewestRobotOf(match);
            AssertThat(match.TryGetRobot(spawned, out _)).IsTrue();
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
            AssertDestroyRefused(match);
            inspected = true;
        });

        AssertThat(inspected).IsTrue();
    }

    [TestCase]
    public void ALanMatchRefusesTheDebugDestroy()
    {
        NavSceneRoot hostNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanHost, out Node3D hostRoot);
        try
        {
            AssertDestroyRefused(hostNav.Arena!.MatchController);
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(hostRoot);
        }
    }

    /// <summary>A debug destroy of the local Side's first Robot is refused at once, and the Robot stays.</summary>
    private static void AssertDestroyRefused(MatchController match)
    {
        EntityId robot = EntityId.None;
        foreach (RobotState state in match.Simulation!.Robots)
        {
            if (state.IsAlive && state.Side == match.LocalSide)
            {
                robot = state.Id;
                break;
            }
        }

        OrderOutcome? answer = null;
        match.Submit(MatchOrder.DebugDestroy(match.LocalSide, robot), outcome => answer = outcome);
        AssertThat(answer.HasValue).IsTrue();
        AssertThat(answer!.Value.Rejection).IsEqual(OrderRejection.InvalidOrder);
        AssertThat(match.Simulation.TryGetRobot(robot, out _)).IsTrue();
    }

    /// <summary>The local Side's live Robot with the highest id: the one spawned last.</summary>
    private static EntityId NewestRobotOf(MatchController match)
    {
        EntityId newest = EntityId.None;
        foreach (RobotState robot in match.Simulation!.Robots)
        {
            if (robot.IsAlive && robot.Side == match.LocalSide && robot.Id.CompareTo(newest) > 0)
            {
                newest = robot.Id;
            }
        }

        return newest;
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
