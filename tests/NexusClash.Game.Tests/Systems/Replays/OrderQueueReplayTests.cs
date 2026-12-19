using NexusClash.Simulation;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Systems.Replays;
using NexusClash.Tests.Systems.Orders;
using static GdUnit4.Assertions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Replays;
using NexusClash.Tests.Shared;

namespace NexusClash.Tests.Systems.Replays;

/// <summary>
/// Queued Orders in Replays (#137, ADR 0009): a Shift order is recorded once, the Orders a Robot
/// later takes off its queue follow from the simulation, and a keyframe holds every Order queue.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public sealed class OrderQueueReplayTests
{
    private const long Second = TickRate.TicksPerSecond;
    private const int MatchSeconds = 45;
    private const int QueuedOrders = 36;

    [AfterTest]
    public void TearDown()
    {
        SceneRoutes.SceneChanger = null;
        TestSceneRoutes.Reset();
    }

    [TestCase(Timeout = 180000)]
    public async Task QueuedOrdersReplayExactlyAndSurviveAKeyframeRestore()
    {
        Replay replay = await RecordWithQueuedOrdersAsync();
        int queuedRecorded = 0;
        foreach (AppliedOrder recorded in replay.Orders)
        {
            if (recorded.Order.IsQueued)
            {
                queuedRecorded++;
            }
        }

        AssertThat(queuedRecorded).IsEqual(QueuedOrders);

        SceneRoutes.SceneChanger = _ => { };
        SceneRoutes.LoadReplay(replay);
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "OrderQueueReplayScene" });
        var nav = NavSceneRoot.Instantiate();
        runner.Scene().AddChild(nav);
        try
        {
            MatchController match = nav.MatchController;
            ReplayPlayer player = nav.ReplayPlayer!;
            match.SimulationSpeed = 0f;
            await runner.SimulateFrames(1);

            await SeekAsync(runner, player, replay.Header.LengthTicks);
            AssertThat(player.IsOutOfSync).IsFalse();

            // Back to the 30 s keyframe, where the Worker still has Orders waiting.
            AssertThat(player.SeekTo(35 * Second)).IsTrue();
            AssertThat(match.CurrentTick).IsEqual(30 * Second);
            AssertThat(match.GetRobots(SideId.Cyan)[0].SimulationState!.Queue.Count).IsGreater(0);
            await SeekAsync(runner, player, replay.Header.LengthTicks);
            AssertThat(player.IsOutOfSync).IsFalse();
            AssertThat(player.VerifiedHashCount).IsEqual(replay.Hashes.Count);
        }
        finally
        {
            runner.Scene().QueueFree();
        }
    }

    private static async Task<Replay> RecordWithQueuedOrdersAsync()
    {
        SceneRoutes.SceneChanger = _ => { };
        SceneRoutes.LoadMatchScene(MatchSettings.Default with { MapSeed = 4129 });
        ISceneRunner runner = ISceneRunner.Load(new Node3D { Name = "OrderQueueRecordScene" });
        var nav = NavSceneRoot.Instantiate();
        runner.Scene().AddChild(nav);
        try
        {
            MatchController match = nav.MatchController;
            match.SimulationSpeed = 0f;
            AssertThat(nav.ReplayRecorder!.IsRecording).IsTrue();
            await runner.SimulateFrames(1);

            Robot worker = match.GetRobots(SideId.Cyan)[0];
            nav.PlayerInput.Selection.SelectSingleRobot(worker);
            Vector3[] points = OrderQueueTests.ThreePointsNear(match, worker.GlobalPosition);
            for (int i = 0; i < QueuedOrders; i++)
            {
                nav.PlayerInput.HandleRightClickTarget(nav, points[i % points.Length], shiftHeld: true);
            }

            while (match.CurrentTick < MatchSeconds * Second && !match.HasMatchEnded)
            {
                match.RunTicks(30);
                if (match.CurrentTick == 30 * Second)
                {
                    AssertThat(worker.SimulationState!.Queue.Count).IsGreater(0);
                }

                await runner.SimulateFrames(1);
            }

            return nav.ReplayRecorder.Snapshot()!;
        }
        finally
        {
            runner.Scene().QueueFree();
        }
    }

    private static async Task SeekAsync(ISceneRunner runner, ReplayPlayer player, long tick)
    {
        player.SeekTo(tick);
        for (int frame = 0; frame < 200 && player.IsSeeking; frame++)
        {
            await runner.SimulateFrames(1);
        }

        AssertThat(player.IsSeeking).IsFalse();
    }
}
