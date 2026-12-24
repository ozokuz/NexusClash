using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Robots;

/// <summary>Robots are match state: a keyframe taken mid-path, mid-gather, restored and continued hashes like a run that never stopped.</summary>
public sealed class RobotKeyframeTests
{
    [Fact]
    public void CaptureMidPathRestoreAndContinueEqualsAnUninterruptedRun()
    {
        List<ulong> uninterrupted = Run(Busy(), 240);

        Match match = Busy();
        List<ulong> resumed = Run(match, 90);
        SimulationKeyframe keyframe = match.CaptureKeyframe();
        Run(match, 60);
        match.RestoreKeyframe(keyframe);
        resumed.AddRange(Run(match, 150));

        Assert.Equal(uninterrupted, resumed);
    }

    [Fact]
    public void RestoringIntoAFreshMatchGivesTheSameRobots()
    {
        Match match = Busy();
        Run(match, 100);
        Match fresh = Busy();

        fresh.RestoreKeyframe(match.CaptureKeyframe());

        Assert.Equal(match.ComputeStateHash(), fresh.ComputeStateHash());
        Assert.Equal(match.Robots.Count, fresh.Robots.Count);
        for (int i = 0; i < match.Robots.Count; i++)
        {
            RobotState a = match.Robots[i];
            RobotState b = fresh.Robots[i];
            Assert.Equal(a.Id, b.Id);
            Assert.Equal(a.Position, b.Position);
            Assert.Equal(a.Mover.Path, b.Mover.Path);
            Assert.Equal(a.Queue.Entries, b.Queue.Entries);
            Assert.Equal(a.Gathering?.Phase, b.Gathering?.Phase);
            Assert.Equal(a.Gathering?.CargoAmount, b.Gathering?.CargoAmount);
        }
    }

    /// <summary>Workers gathering, a group crossing the map with queued moves, and Robots in each other's way.</summary>
    private static Match Busy()
    {
        Match match = TestMatches.OnFlatGround();
        EntityId station = match.AddBuilding(SideId.Cyan, TestMatches.Station, Vector3.Zero);
        match.AddDeposit(RawResourceType.Wood, new Vector3(5f, 0f, 0f), 40);
        match.AddDeposit(RawResourceType.Wood, new Vector3(-5f, 0f, 1f), 40);
        for (int i = 0; i < 3; i++)
        {
            EntityId worker = match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-2f + i * 2f, 0f, 3f));
            TestOrders.For(match, MatchOrderKind.AssignWorker, [worker], station);
        }

        List<EntityId> group = new();
        for (int i = 0; i < 6; i++)
        {
            group.Add(match.SpawnRobot(SideId.Orange, TestMatches.CombatRobot, new Vector3(-12f + (i % 3) * 1.2f, 0f, -10f + (i / 3) * 1.2f)));
        }

        TestOrders.Move(match, [.. group], new Vector3(10f, 0f, 8f));
        TestOrders.Queue(match, MatchOrderKind.Move, [.. group], point: new Vector3(-10f, 0f, 10f));

        return match;
    }

    private static List<ulong> Run(Match match, int ticks)
    {
        List<ulong> hashes = new();
        for (int i = 0; i < ticks; i++)
        {
            TestMatches.RunTicks(match, 1);
            hashes.Add(match.ComputeStateHash());
        }

        return hashes;
    }
}
