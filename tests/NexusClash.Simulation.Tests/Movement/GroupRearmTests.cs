using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Tests.Combat;
using NexusClash.Simulation.Tests.Shared;
using Xunit;

namespace NexusClash.Simulation.Tests.Movement;

/// <summary>
/// A group sent to Rearm at one Munitions Factory all rearm: Robots that have rearmed, or wait
/// there for Ammo, step aside for teammates still on the way instead of standing in their path (#53).
/// </summary>
public sealed class GroupRearmTests(ITestOutputHelper output)
{
    public enum Layout
    {
        Open,
        OneFreeFace,
        FiveMetresPastGap,
        OneMetrePastGap,
    }

    /// <summary>
    /// Each layout with its group size and how long it may take to rearm, from five start offsets: a
    /// single offset misses the deadlocks. Measured with #53 (worst of the five): 6.0 s in the open,
    /// 7.5 s at one free face, 11.0 s with the factory 5 m past the gap, 11.6 s (12 Robots: 6.7 s) 1 m
    /// past it. Before #53, 1 m past the gap left a Robot unarmed after 90 s from three of six offsets.
    /// </summary>
    public static TheoryData<Layout, int, float, float> Groups()
    {
        TheoryData<Layout, int, float, float> data = new();
        (Layout, int, float)[] groups = [(Layout.Open, 20, 8f), (Layout.OneFreeFace, 24, 10f), (Layout.FiveMetresPastGap, 20, 14f), (Layout.OneMetrePastGap, 20, 15f), (Layout.OneMetrePastGap, 12, 9f)];
        foreach ((Layout layout, int robots, float seconds) in groups)
        {
            foreach (float startZ in (float[])[-4f, -3f, -2f, -1f, 0f])
            {
                data.Add(layout, robots, startZ, seconds);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Groups))]
    public void EveryRobotOfAGroupRearms(Layout layout, int robots, float startZ, float seconds)
    {
        (Match match, EntityId factory, List<EntityId> group) = Stage(layout, robots, startZ);
        CombatTestMatches.AddAmmo(match, SideId.Cyan, robots * Magazine(match, group[0]));

        Assert.Equal(robots, TestOrders.For(match, MatchOrderKind.Rearm, [.. group], factory).Accepted);

        AssertAllRearmWithin(match, group, seconds);
    }

    [Theory]
    [MemberData(nameof(Groups))]
    public void EveryRobotOfAGroupRearmsByAutoRearm(Layout layout, int robots, float startZ, float seconds)
    {
        (Match match, _, List<EntityId> group) = Stage(layout, robots, startZ);
        CombatTestMatches.AddAmmo(match, SideId.Cyan, robots * Magazine(match, group[0]));
        foreach (EntityId id in group)
        {
            match.SetAmmo(id, 1);
        }

        // A tough, unarmed enemy behind the group: each Idle Robot fires its last shot at it by
        // itself, goes to rearm, and stands Idle at the factory once rearmed.
        EntityId enemy = match.SpawnRobot(SideId.Orange, TestMatches.Runner, new Vector3(-13f, 0f, startZ + 1.8f));
        match.SetAmmo(enemy, 0);
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SetAutoRearm(SideId.Cyan, [.. group], true)).Succeeded);

        AssertAllRearmWithin(match, group, seconds);
    }

    [Theory]
    [MemberData(nameof(Groups))]
    public void EveryRobotOfAGroupRearmsWhenAmmoRunsShortAndThenArrives(Layout layout, int robots, float startZ, float seconds)
    {
        (Match match, EntityId factory, List<EntityId> group) = Stage(layout, robots, startZ);
        int magazine = Magazine(match, group[0]);
        CombatTestMatches.AddAmmo(match, SideId.Cyan, robots / 2 * magazine);

        Assert.Equal(robots, TestOrders.For(match, MatchOrderKind.Rearm, [.. group], factory).Accepted);
        TestMatches.RunUntil(match, () => group.Any(id => match.GetRobot(id).Weapon!.Order == CombatOrder.WaitingForAmmo), seconds);
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);
        Assert.Contains(group, id => match.GetRobot(id).Weapon!.Order == CombatOrder.WaitingForAmmo);
        CombatTestMatches.AddAmmo(match, SideId.Cyan, (robots - (robots / 2)) * magazine);

        AssertAllRearmWithin(match, group, seconds);
    }

    private void AssertAllRearmWithin(Match match, List<EntityId> group, float seconds)
    {
        float started = match.Tick / (float)TickRate.TicksPerSecond;
        bool done = TestMatches.RunUntil(match, () => group.All(id => IsFull(match, id)), seconds);
        float took = (match.Tick / (float)TickRate.TicksPerSecond) - started;
        output.WriteLine($"took {took:0.0} s");
        Assert.True(done, $"after {seconds} s, {group.Count(id => !IsFull(match, id))} of {group.Count} Robots had not rearmed");
    }

    private static bool IsFull(Match match, EntityId id) => match.GetRobot(id).Weapon!.IsMagazineFull;

    private static int Magazine(Match match, EntityId id) => match.GetRobot(id).Weapon!.MagazineCapacity;

    /// <summary>
    /// Stages <paramref name="layout"/>: a Cyan Munitions Factory east of a block of
    /// <paramref name="robots"/> empty Combat robots whose front-left Robot stands at (-8, <paramref name="startZ"/>).
    /// </summary>
    private static (Match Match, EntityId Factory, List<EntityId> Group) Stage(Layout layout, int robots, float startZ)
    {
        Match match = layout is Layout.FiveMetresPastGap or Layout.OneMetrePastGap ? GapLayouts.WithAOneCellGap() : TestMatches.OnFlatGround();
        Vector3 at = layout switch
        {
            // The gap runs from x = -2 to 2 and z = 0 to 1; the factory's 3 m face looks back at it.
            Layout.FiveMetresPastGap => new Vector3(8.5f, 0f, 0.5f),
            Layout.OneMetrePastGap => new Vector3(4.5f, 0f, 0.5f),
            _ => new Vector3(6.5f, 0f, 0.5f),
        };
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, at);
        if (layout == Layout.OneFreeFace)
        {
            // HQs flush on its north, south and east faces: only the west face, towards the Robots, is free.
            match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(6f, 0f, 4f));
            match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(6f, 0f, -3f));
            match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(10f, 0f, 1f));
        }

        List<EntityId> group = GapLayouts.SpawnBlock(match, new Vector3(-8f, 0f, startZ), robots);
        foreach (EntityId id in group)
        {
            match.SetAmmo(id, 0);
        }

        return (match, factory, group);
    }
}
