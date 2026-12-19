using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Robots;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Robots;

/// <summary>
/// Each phase runs Robots in entity-id order (Sides in Seat order first), never in the order
/// Orders were given: the same Orders given in another order play out bit for bit the same.
/// </summary>
public sealed class IterationOrderTests
{
    [Fact]
    public void OrdersGivenInAnotherOrderPlayOutTheSame()
    {
        Assert.Equal(Run(reverse: false), Run(reverse: true));
    }

    [Fact]
    public void RobotsListInEntityIdOrder()
    {
        Match match = TestMatches.OnFlatGround();
        match.SpawnRobot(SideId.Orange, TestMatches.Worker, new Vector3(4f, 0f, 0f));
        match.SpawnRobot(SideId.Cyan, TestMatches.Worker, new Vector3(-4f, 0f, 0f));
        match.SpawnRobot(SideId.Orange, TestMatches.CombatRobot, new Vector3(0f, 0f, 4f));

        List<int> ids = new();
        foreach (RobotState robot in match.Robots)
        {
            ids.Add(robot.Id.Value);
        }

        Assert.Equal(ids.Count, match.Robots.Count);
        List<int> sorted = new(ids);
        sorted.Sort();
        Assert.Equal(sorted, ids);
    }

    private static List<ulong> Run(bool reverse)
    {
        Match match = TestMatches.OnFlatGround();
        List<EntityId> robots = new();
        for (int i = 0; i < 8; i++)
        {
            SideId side = i % 2 == 0 ? SideId.Cyan : SideId.Orange;
            robots.Add(match.SpawnRobot(side, TestMatches.CombatRobot, new Vector3(-10f + i * 0.9f, 0f, (i % 2) * 6f - 3f)));
        }

        // Head-on crossings, so avoidance between them matters.
        List<int> order = new();
        for (int i = 0; i < robots.Count; i++)
        {
            order.Add(reverse ? robots.Count - 1 - i : i);
        }

        foreach (int i in order)
        {
            Vector3 at = match.GetRobot(robots[i]).Position;
            SideId side = match.GetRobot(robots[i]).Side;
            match.Submit(side, MatchOrder.GroupMove(MatchOrderKind.Move, side, [robots[i]], new Vector3(-at.X, 0f, -at.Z), -1f, TestOrders.StoppingDistance));
        }

        List<ulong> hashes = new();
        for (int t = 0; t < 200; t++)
        {
            TestMatches.RunTicks(match, 1);
            hashes.Add(match.ComputeStateHash());
        }

        return hashes;
    }
}
