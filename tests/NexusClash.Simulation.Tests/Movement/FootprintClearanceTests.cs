using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Tests.Shared;

namespace NexusClash.Simulation.Tests.Movement;

/// <summary>
/// No part of a Unit's body enters a building's footprint, whether the Unit is moving past it or
/// standing by it when others shove it aside (ADR 0016).
/// </summary>
public sealed class FootprintClearanceTests
{
    private const int MaxSeconds = 30;

    /// <summary>What rounding in positions and ORCA's half-planes may cost, in metres.</summary>
    private const float RoundingError = 0.001f;

    [Fact]
    public void UnitsMovingThroughAOneCellGapKeepTheirBodiesOutOfTheFootprints()
    {
        Match match = GapLayouts.WithAOneCellGap();

        List<EntityId> group = GapLayouts.SpawnBlock(match, new Vector3(-8f, 0f, -2f), 20);
        Assert.Equal(group.Count, TestOrders.Move(match, [.. group], new Vector3(8f, 0f, 0f)).Accepted);

        AssertStaysOutOfFootprints(match);
    }

    [Fact]
    public void UnitsMovingRoundABuildingKeepTheirBodiesOutOfItsFootprint()
    {
        Match match = TestMatches.OnFlatGround();
        match.AddBuilding(SideId.Orange, TestMatches.Hq, Vector3.Zero);
        List<EntityId> group = GapLayouts.SpawnBlock(match, new Vector3(-6f, 0f, -2f), 20);
        Assert.Equal(group.Count, TestOrders.Move(match, [.. group], new Vector3(6f, 0f, 0f)).Accepted);

        AssertStaysOutOfFootprints(match);
    }

    [Fact]
    public void StandingUnitsShovedAgainstABuildingKeepTheirBodiesOutOfItsFootprint()
    {
        // A row stands along the HQ's west face, touching it; a group walks along the row and through it.
        Match match = TestMatches.OnFlatGround();
        match.AddBuilding(SideId.Orange, TestMatches.Hq, Vector3.Zero);
        float radius = match.Definitions.GetUnit(TestMatches.CombatRobot).Radius;
        List<EntityId> standing = [];
        for (int i = 0; i < 4; i++)
        {
            standing.Add(match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-2f - radius, 0f, -1.5f + i)));
        }

        Vector3[] startedAt = [.. standing.Select(id => match.GetUnit(id).Position)];
        List<EntityId> walkers = [];
        for (int i = 0; i < 6; i++)
        {
            walkers.Add(match.SpawnUnit(SideId.Cyan, TestMatches.CombatRobot, new Vector3(-2.4f - (i % 2 * 1.2f), 0f, -5f - (i / 2 * 1.2f))));
        }

        Assert.Equal(walkers.Count, TestOrders.Move(match, [.. walkers], new Vector3(-2.6f, 0f, 6f)).Accepted);

        AssertStaysOutOfFootprints(match);
        Assert.Contains(standing.Zip(startedAt), pair => Vector3.Distance(match.GetUnit(pair.First).Position, pair.Second) > 0.1f);
    }

    [Fact]
    public void AWorkerPassesCloseByTwoTreesWithoutGettingStuck()
    {
        // The corners of the trees lie so that a loose outline of the navmesh skips one of them (#324).
        Match match = TestMatches.OnFlatGround();
        match.AddDeposit(ShippedGoods.Wood, new Vector3(2f, 0f, -8f), 100);
        match.AddDeposit(ShippedGoods.Wood, new Vector3(-1f, 0f, -6f), 100);
        match.Step();
        EntityId worker = match.SpawnUnit(SideId.Cyan, TestMatches.Worker, new Vector3(6f, 0f, -7.3f));
        Vector3 end = new(-7f, 0f, -6.69f);
        Assert.Equal(1, TestOrders.Move(match, [worker], end).Accepted);

        AssertStaysOutOfFootprints(match);
        Assert.True(Vector3.Distance(match.GetUnit(worker).Position, end) < 0.5f, "the Worker stopped short of its end");
    }

    /// <summary>Runs until every Unit has stopped, checking on every tick that no body is inside a footprint.</summary>
    private static void AssertStaysOutOfFootprints(Match match)
    {
        float deepest = 0f;
        bool stopped = TestMatches.RunUntil(match, () =>
        {
            deepest = Math.Max(deepest, DeepestBody(match));
            return match.Units.All(unit => !unit.Mover.IsMoving);
        }, MaxSeconds);

        Assert.True(stopped, "the Units never arrived");
        Assert.True(deepest <= RoundingError, $"a Unit's body was {deepest:0.0000} m inside a footprint");
    }

    /// <summary>How far, in metres, the Unit body deepest inside a footprint is in it; at most zero when none is.</summary>
    private static float DeepestBody(Match match) =>
        match.Units.Max(unit => match.Pathfinder.Footprints.Values.Max(footprint => unit.Radius - DistanceTo(footprint, unit)));

    /// <summary>How far the Unit's centre is from <paramref name="footprint"/>'s edge; zero inside it. The footprints here are not turned.</summary>
    private static float DistanceTo(NavFootprint footprint, UnitState unit)
    {
        float dx = Math.Max(Math.Abs(unit.Position.X - footprint.Center.X) - (footprint.Size.X * 0.5f), 0f);
        float dz = Math.Max(Math.Abs(unit.Position.Z - footprint.Center.Z) - (footprint.Size.Y * 0.5f), 0f);
        return MathF.Sqrt((dx * dx) + (dz * dz));
    }
}
