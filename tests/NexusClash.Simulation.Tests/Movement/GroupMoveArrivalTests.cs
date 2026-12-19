using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Orders;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Movement;

/// <summary>
/// On a generated map, every Robot of a group move gets to its spot and stops: none is left
/// pressing forever against Robots that arrived first, around the HQ or across the map.
/// </summary>
public sealed class GroupMoveArrivalTests
{
    private const int SettleSeconds = 30;

    [Fact]
    public void EveryRobotOfAGroupMoveArrivesAndStops()
    {
        Match match = TestMatches.OnGeneratedMap();
        Vector3 cyanHq = match.GetBuilding(match.StartingHqOf(SideId.Cyan)).Position;
        Vector3 orangeHq = match.GetBuilding(match.StartingHqOf(SideId.Orange)).Position;

        // Past the HQ, from its west side to its east side.
        List<EntityId> aroundHq = [];
        for (int i = 0; i < 6; i++)
        {
            aroundHq.Add(Spawn(match, cyanHq + new Vector3(-6f, 0f, -1.5f + (i * 0.9f))));
        }

        Assert.True(match.TrySampleNavMesh(cyanHq + new Vector3(7f, 0f, 0f), 4f, out Vector3 pastHq));
        Assert.True(OrderTestMatches.Move(match, SideId.Cyan, [.. aroundHq], pastHq).Succeeded);
        TestMatches.RunTicks(match, SettleSeconds * TickRate.TicksPerSecond);
        AssertAllStopped(match, aroundHq, "around the HQ");

        // A bigger group across the map, the opening Workers included.
        List<EntityId> acrossMap = [.. Observer.Observe(match, Viewer.Of(SideId.Cyan)).Robots.Where(r => r.Side == SideId.Cyan).Select(r => r.Id)];
        for (int i = 0; i < 10; i++)
        {
            acrossMap.Add(Spawn(match, cyanHq + new Vector3(4f + (i % 5 * 1.2f), 0f, 4f + (i / 5 * 1.2f))));
        }

        Assert.True(OrderTestMatches.Move(match, SideId.Cyan, [.. acrossMap], Vector3.Lerp(cyanHq, orangeHq, 0.75f)).Succeeded);
        TestMatches.RunTicks(match, SettleSeconds * 2 * TickRate.TicksPerSecond);
        AssertAllStopped(match, acrossMap, "across the map");
    }

    private static EntityId Spawn(Match match, Vector3 near)
    {
        Assert.True(match.TrySampleNavMesh(near, 4f, out Vector3 at));
        return match.SpawnRobot(SideId.Cyan, TestMatches.CombatRobot, at);
    }

    private static void AssertAllStopped(Match match, List<EntityId> group, string move)
    {
        MatchView view = Observer.Observe(match, Viewer.Of(SideId.Cyan));
        foreach (EntityId id in group)
        {
            Assert.True(view.TryGetRobot(id, out RobotView robot));
            Assert.False(robot.IsMoving, $"Robot {id.Value} is still moving {move}, at {robot.Position}");
        }
    }
}
