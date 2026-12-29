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
/// A group sent to Rearm at one Munitions Factory all rearm: Units that have rearmed, or wait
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
        OneMetrePastGapInRock,
    }

    /// <summary>
    /// Each layout with its group size and how long it may take to rearm, from five start offsets and from
    /// those where groups jammed before #308: a jam depends on the start to within centimetres. The worst of
    /// all 81 starts from -4 to 0, 5 cm apart: 7.0 s in the open and at one free face, 9.3 s with the factory
    /// 5 m past the gap, 8.7 s (12 Units: 7.1 s) 1 m past it, 7.7 s past the gap in rock. Before #308 up to
    /// four of the 81 left a Unit unarmed after 60 s.
    /// </summary>
    public static TheoryData<Layout, int, float, float> Groups()
    {
        TheoryData<Layout, int, float, float> data = new();
        (Layout, int, float, int[])[] groups =
        [
            (Layout.Open, 20, 8f, [0, 20, 40, 60, 80]),
            (Layout.OneFreeFace, 24, 10f, [0, 20, 40, 60, 80]),
            (Layout.FiveMetresPastGap, 20, 11f, [0, 9, 20, 23, 40, 60, 80]),
            (Layout.OneMetrePastGap, 20, 11f, [0, 20, 40, 49, 58, 60, 66, 78, 80]),
            (Layout.OneMetrePastGap, 12, 9f, [0, 20, 40, 60, 80]),
            (Layout.OneMetrePastGapInRock, 20, 11f, [24, 48]),
        ];
        foreach ((Layout layout, int units, float seconds, int[] starts) in groups)
        {
            foreach (int start in starts)
            {
                data.Add(layout, units, -4f + (start * 0.05f), seconds);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Groups))]
    public void EveryUnitOfAGroupRearms(Layout layout, int units, float startZ, float seconds)
    {
        (Match match, EntityId factory, List<EntityId> group) = Stage(layout, units, startZ);
        CombatTestMatches.AddAmmo(match, SideId.Cyan, units * Magazine(match, group[0]));

        Assert.Equal(units, TestOrders.For(match, MatchOrderKind.Rearm, [.. group], factory).Accepted);

        AssertAllRearmWithin(match, group, seconds);
    }

    [Theory]
    [MemberData(nameof(Groups))]
    public void EveryUnitOfAGroupRearmsByAutoRearm(Layout layout, int units, float startZ, float seconds)
    {
        (Match match, _, List<EntityId> group) = Stage(layout, units, startZ);
        CombatTestMatches.AddAmmo(match, SideId.Cyan, units * Magazine(match, group[0]));
        foreach (EntityId id in group)
        {
            match.SetAmmo(id, 1);
        }

        // A tough, unarmed enemy behind the group: each Idle Unit fires its last shot at it by
        // itself, goes to rearm, and stands Idle at the factory once rearmed.
        EntityId enemy = match.SpawnUnit(SideId.Orange, TestMatches.Runner, new Vector3(-13f, 0f, startZ + 1.8f));
        match.SetAmmo(enemy, 0);
        Assert.True(TestMatches.Order(match, SideId.Cyan, MatchOrder.SetAutoRearm(SideId.Cyan, [.. group], true)).Succeeded);

        AssertAllRearmWithin(match, group, seconds);
    }

    [Theory]
    [MemberData(nameof(Groups))]
    public void EveryUnitOfAGroupRearmsWhenAmmoRunsShortAndThenArrives(Layout layout, int units, float startZ, float seconds)
    {
        (Match match, EntityId factory, List<EntityId> group) = Stage(layout, units, startZ);
        int magazine = Magazine(match, group[0]);
        CombatTestMatches.AddAmmo(match, SideId.Cyan, units / 2 * magazine);

        Assert.Equal(units, TestOrders.For(match, MatchOrderKind.Rearm, [.. group], factory).Accepted);
        TestMatches.RunUntil(match, () => group.Any(id => match.GetUnit(id).Weapon!.Order == CombatOrder.WaitingForAmmo), seconds);
        TestMatches.RunTicks(match, 2 * TickRate.TicksPerSecond);
        Assert.Contains(group, id => match.GetUnit(id).Weapon!.Order == CombatOrder.WaitingForAmmo);
        CombatTestMatches.AddAmmo(match, SideId.Cyan, (units - (units / 2)) * magazine);

        AssertAllRearmWithin(match, group, seconds);
    }

    private void AssertAllRearmWithin(Match match, List<EntityId> group, float seconds)
    {
        float started = match.Tick / (float)TickRate.TicksPerSecond;
        bool done = TestMatches.RunUntil(match, () => group.All(id => IsFull(match, id)), seconds);
        float took = (match.Tick / (float)TickRate.TicksPerSecond) - started;
        output.WriteLine($"took {took:0.0} s");
        Assert.True(done, $"after {seconds} s, {group.Count(id => !IsFull(match, id))} of {group.Count} Units had not rearmed");
    }

    private static bool IsFull(Match match, EntityId id) => match.GetUnit(id).Weapon!.IsMagazineFull;

    private static int Magazine(Match match, EntityId id) => match.GetUnit(id).Weapon!.MagazineCapacity;

    /// <summary>
    /// Stages <paramref name="layout"/>: a Cyan Munitions Factory east of a block of
    /// <paramref name="units"/> empty Combat units whose front-left Unit stands at (-8, <paramref name="startZ"/>).
    /// </summary>
    private static (Match Match, EntityId Factory, List<EntityId> Group) Stage(Layout layout, int units, float startZ)
    {
        Match match = layout switch
        {
            Layout.FiveMetresPastGap or Layout.OneMetrePastGap => GapLayouts.WithAOneCellGap(),
            Layout.OneMetrePastGapInRock => GapLayouts.WithAOneCellGapInRock(),
            _ => TestMatches.OnFlatGround(),
        };
        Vector3 at = layout switch
        {
            // The gap runs from x = -2 to 2 and z = 0 to 1; the factory's 3 m face looks back at it.
            Layout.FiveMetresPastGap => new Vector3(8.5f, 0f, 0.5f),
            Layout.OneMetrePastGapInRock => new Vector3(3.5f, 0f, 0.5f),
            Layout.OneMetrePastGap => new Vector3(4.5f, 0f, 0.5f),
            _ => new Vector3(6.5f, 0f, 0.5f),
        };
        EntityId factory = match.AddBuilding(SideId.Cyan, TestMatches.MunitionsFactory, at);
        if (layout == Layout.OneFreeFace)
        {
            // HQs flush on its north, south and east faces: only the west face, towards the Units, is free.
            match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(6f, 0f, 4f));
            match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(6f, 0f, -3f));
            match.AddBuilding(SideId.Orange, TestMatches.Hq, new Vector3(10f, 0f, 1f));
        }

        List<EntityId> group = GapLayouts.SpawnBlock(match, new Vector3(-8f, 0f, startZ), units);
        foreach (EntityId id in group)
        {
            match.SetAmmo(id, 0);
        }

        return (match, factory, group);
    }
}
