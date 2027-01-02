using System.Numerics;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Tests.Navigation;

/// <summary>Ground that a clock closes and opens again (ADR 0053), as whoever looks for a way finds it.</summary>
public sealed class TimedGroundPathTests
{
    private const int Low = 1;
    private const int Deep = 2;

    private static readonly Vector3 _west = new(-15f, 0f, 0f);
    private static readonly Vector3 _east = new(15f, 0f, 0f);

    /// <summary>Two hills with a strip between them that closes: no way while it is closed, the same way as before once it is open, and the other mark closes nothing here.</summary>
    [Fact]
    public void AWayOverClosedGroundIsGoneUntilItOpens()
    {
        DotRecastPathfinder pathfinder = new(Strip(toZ: 16));
        NavPath before = pathfinder.FindPath(_west, _east);
        Assert.True(before.IsComplete);

        pathfinder.CloseTimedGround(1 << (Deep - 1));
        Assert.True(pathfinder.FindPath(_west, _east).IsComplete);

        pathfinder.CloseTimedGround(1 << (Low - 1));
        NavPath closed = pathfinder.FindPath(_west, _east);
        Assert.False(closed.IsComplete);
        Assert.True(closed.Corners[^1].X <= -4f + 0.3f, $"the way should end on the hill, not at {closed.Corners[^1]}");
        Assert.NotEqual(pathfinder.IslandAt(_west), pathfinder.IslandAt(_east));
        Assert.False(pathfinder.IsStraightWalkable(_west, _east));
        Assert.True(pathfinder.TryFindNearestPoint(new Vector3(-3f, 0f, 0f), out Vector3 ashore, new Vector3(4f, 2f, 4f)));
        Assert.True(ashore.X <= -4f + 0.3f);

        pathfinder.CloseTimedGround(0);
        Assert.Equal(before.Corners, pathfinder.FindPath(_west, _east).Corners);
    }

    /// <summary>A strip with a dry way at its northern end: closed, everybody goes round by it. A shut gate and a closed strip close both, each for whom it does.</summary>
    [Fact]
    public void WhoCannotWadeGoesRoundByTheDryWay()
    {
        DotRecastPathfinder pathfinder = new(Strip(toZ: 12));
        pathfinder.CloseTimedGround(1 << (Low - 1));

        NavPath round = pathfinder.FindPath(_west, _east);

        Assert.True(round.IsComplete);
        Assert.Contains(round.Corners, corner => corner.Z > 4f - 0.3f);

        pathfinder.SetFootprint(new EntityId(3), new NavFootprint(new Vector3(0f, 0f, 6f), new Vector2(1f, 4f), PassWidth: 2f, Keeper: 1));
        pathfinder.ApplyChanges();
        Assert.True(pathfinder.FindPath(_west, _east).IsComplete);
        Assert.False(pathfinder.FindPath(_west, _east, closed: 1 << 1).IsComplete);
    }

    /// <summary>48 × 16 cells of flat ground, where the cells within 4 m of the middle close, from the southern edge up to row <paramref name="toZ"/>.</summary>
    private static MapTerrain Strip(int toZ)
    {
        var terrain = MapTerrain.CreateFlat(48, 16);
        for (int z = 0; z < toZ; z++)
        {
            for (int x = 20; x < 28; x++)
            {
                terrain.SetMark(terrain.Index(x, z), Low);
            }
        }

        return terrain;
    }
}
