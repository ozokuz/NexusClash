using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Data;
using NexusClash.Tools;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Net;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Lan;
using NexusClash.Tests.Shared;
using NexusClash.World;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Match;

/// <summary>
/// The Host draws its Robots from its own <c>MatchView</c> alone, as a Guest or a Replay of the same
/// Side would: a Robot has a node only while the view shows it, so an enemy its Team has never seen
/// has none, and one that leaves sight goes.
/// </summary>
[TestSuite]
public sealed class HostViewFogTests
{
    [TestCase]
    [RequireGodotRuntime]
    public async Task AnEnemyLeavingSightLosesItsNodeAndIsDrawnWhereItStandsWhenSeenAgain()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "HostViewFogScene" });
        Node3D root = new() { Name = "HostViewFogRoot" };
        runner.Scene().AddChild(root);

        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;

            // Orange's Bot would order the enemy about once its decision interval falls inside the
            // test's ticks, which depends on how many ticks the frame below ran.
            match.SetBotEnabled(false);
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            // Orange's opening Robots stand by its HQ, where Cyan has never looked: no node.
            foreach (RobotState unseen in TestRobots.Of(match, SideId.Orange))
            {
                AssertThat(match.LastView!.Sees(unseen.Id)).IsFalse();
                AssertThat(match.TryGetRobot(unseen.Id, out _)).IsFalse();
            }

            Vector3 seenAt = new(10f, 0f, 10f);
            EntityId enemy = MatchStaging.SpawnRobot(match, SideId.Orange, RobotIds.CombatRobot, seenAt);
            Robot scout = match.SpawnRobot(SideId.Cyan, RobotIds.Worker, new Vector3(8f, 0f, 10f));
            match.RunTicks(1);
            AssertThat(match.LastView!.Sees(enemy)).IsTrue();
            AssertThat(match.TryGetRobot(enemy, out Robot? seen)).IsTrue();

            // The scout leaves; the enemy moves on where Cyan cannot see it. Its node goes with it.
            Vector3 hiddenAt = new(14f, 0f, 14f);
            MatchStaging.WalkRobot(scout, new Vector3(-40f, 0f, -40f));
            MatchStaging.WalkRobot(match, enemy, hiddenAt);

            AssertThat(match.LastView!.Sees(enemy)).IsFalse();
            AssertThat(match.TryGetRobot(enemy, out _)).IsFalse();
            AssertThat(seen!.IsAlive).IsFalse();

            // Seen again, it gets a node where it stands now.
            MatchStaging.WalkRobot(scout, new Vector3(12f, 0f, 14f));

            AssertThat(match.LastView!.Sees(enemy)).IsTrue();
            AssertThat(match.TryGetRobot(enemy, out Robot? again)).IsTrue();
            AssertThat(again!.GlobalPosition.DistanceTo(TestRobots.PositionOf(match, enemy))).IsLess(0.01f);
            AssertThat(again.GlobalPosition.DistanceTo(hiddenAt)).IsLess(1f);
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }
    }

    [TestCase]
    [RequireGodotRuntime]
    public async Task AHostAndAGuestShownTheSameViewDrawTheSameRobotsAfterEveryTick()
    {
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "HostGuestParityScene" });
        Node3D root = new() { Name = "HostGuestParityRoot" };
        runner.Scene().AddChild(root);
        Node3D? guestRoot = null;

        // Each tick of the Host's match: the Robots it drew, and Cyan's view of it as a snapshot.
        List<(int[] Drawn, byte[] Snapshot)> ticks = [];
        try
        {
            ArenaBuildResult arena = await NavTestHelper.BuildArenaAndSyncAsync(runner, root);
            MatchController match = arena.MatchController;
            match.SetBotEnabled(false);
            match.InitializeMatch();
            await runner.SimulateFrames(1);

            void Tick()
            {
                MatchView? before = match.LastView;
                match.RunTicks(1);
                MatchView after = match.LastView!;
                ticks.Add((DrawnRobots(match), MatchSnapshot.Encode(after, [.. Observer.FilterEvents(match.LastTick!.Events, before, after)])));
            }

            void Order(MatchOrder order)
            {
                OrderOutcome? outcome = null;
                match.Submit(order, answer => outcome = answer);
                Tick();
                AssertThat(outcome is { Succeeded: true }).IsTrue();
            }

            // A never-seen enemy: Orange's opening Robots.
            Tick();
            EntityId neverSeen = TestRobots.Of(match, SideId.Orange)[0].Id;
            AssertThat(match.TryGetRobot(neverSeen, out _)).IsFalse();

            // One that comes into sight, then leaves it.
            Vector3 hq = match.PlayerHq!.GlobalPosition;
            EntityId wanderer = MatchStaging.SpawnRobot(match, SideId.Orange, RobotIds.Worker, OpenGround.Near(match, hq + new Vector3(6f, 0f, 4f), 1f));
            Tick();
            AssertThat(match.TryGetRobot(wanderer, out _)).IsTrue();
            Order(MatchOrder.GroupMove(MatchOrderKind.Move, SideId.Orange, [wanderer], match.OrangeHq!.GlobalPosition.ToNumerics(), -1f, 0f));
            for (int i = 0; i < 1200 && TestRobots.State(match, wanderer).Mover.IsMoving; i++)
            {
                Tick();
            }

            AssertThat(match.LastView!.Sees(wanderer)).IsFalse();
            AssertThat(match.TryGetRobot(wanderer, out _)).IsFalse();

            // It is killed in the fog, then one is killed in sight.
            Order(MatchOrder.DebugDestroy(SideId.Orange, wanderer));
            AssertThat(match.Simulation!.TryGetRobot(wanderer, out _)).IsFalse();
            EntityId doomed = MatchStaging.SpawnRobot(match, SideId.Orange, RobotIds.Worker, OpenGround.Near(match, hq + new Vector3(-6f, 0f, 4f), 1f));
            Tick();
            AssertThat(match.TryGetRobot(doomed, out _)).IsTrue();
            Order(MatchOrder.DebugDestroy(SideId.Orange, doomed));
            AssertThat(match.TryGetRobot(doomed, out _)).IsFalse();
        }
        finally
        {
            NavTestHelper.DisposeArenaRoot(root);
        }

        // A Guest shown each of those views draws the same Robots the Host drew.
        try
        {
            NavSceneRoot guestNav = LanTestHelper.CreateLanMatchScene(NetworkRole.LanGuest, out guestRoot);
            MatchController guest = guestNav.Arena!.MatchController;
            for (int i = 0; i < ticks.Count; i++)
            {
                LanTestHelper.ApplySerializedSnapshot(guest.LanSync!, ticks[i].Snapshot);
                AssertThat(DrawnRobots(guest)).OverrideFailureMessage($"Tick {i} of {ticks.Count}").ContainsExactly(ticks[i].Drawn);
            }
        }
        finally
        {
            LanTestHelper.CleanupLanAndUi(guestRoot);
        }
    }

    /// <summary>The ids of the live Robot nodes <paramref name="match"/> draws, in order.</summary>
    private static int[] DrawnRobots(MatchController match) =>
        [.. match.Sides
            .SelectMany(side => match.GetRobots(side))
            .Where(robot => GodotObject.IsInstanceValid(robot) && robot.IsAlive && !robot.IsQueuedForDeletion())
            .Select(robot => robot.Id.Value)
            .OrderBy(id => id)];
}
