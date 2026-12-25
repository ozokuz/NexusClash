using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Economy;

/// <summary>
/// The Exchange as it stands on the Map: it belongs to no Side, can't be damaged and is known to everyone from the start. Where
/// it stands follows from the Map, so it is not part of the walked state.
/// </summary>
public sealed record Exchange(EntityId Id, Vector3 Position, Vector2 Footprint)
{
    internal NavFootprint NavFootprint => new(Position, Footprint);

    /// <summary>True when a footprint of these half-extents round <paramref name="center"/> would share ground with it.</summary>
    internal bool Overlaps(Vector3 center, float halfX, float halfZ) =>
        PlacementPreview.FootprintsOverlap(center, halfX, halfZ, Position, Footprint);

    /// <summary>
    /// The spot nearest the middle of <paramref name="map"/> for it: open, level ground with room all round, clear of Ramps,
    /// Obstacles and <paramref name="taken"/> ground, so that every way past it stays open. Null when the Map has none.
    /// </summary>
    internal static Vector3? FindSpot(GeneratedMap map, BuildGrid grid, EconomyRecord economy, float rampClearance, IReadOnlyList<NavFootprint> taken)
    {
        MapTerrain terrain = map.Terrain;
        NavFootprint[] blocked = [.. taken, .. map.Obstacles.Select(obstacle => new NavFootprint(obstacle.GroundCenter, new Vector2(obstacle.Size.X, obstacle.Size.Z)))];
        Vector2 footprint = new(economy.ExchangeCells * BuildGrid.CellSize);
        float reach = (footprint.X * 0.5f) + (economy.ExchangeClearCells * BuildGrid.CellSize);
        Vector3 middle = new(grid.Origin.X + (grid.CellsX * BuildGrid.CellSize * 0.5f), 0f, grid.Origin.Y + (grid.CellsZ * BuildGrid.CellSize * 0.5f));
        int most = SimMath.Max(grid.CellsX, grid.CellsZ) / 2;
        Vector3? best = null;
        float nearest = float.MaxValue;

        // Ring by ring; a ring's corners are further away than its sides, so the search goes on until no nearer spot can come.
        for (int ring = 0; ring <= most && ring * BuildGrid.CellSize <= nearest; ring++)
        {
            for (int z = -ring; z <= ring; z++)
            {
                int step = SimMath.Abs(z) == ring ? 1 : 2 * ring;
                for (int x = -ring; x <= ring; x += step)
                {
                    Vector3 spot = grid.SnapFootprint(middle + new Vector3(x * BuildGrid.CellSize, 0f, z * BuildGrid.CellSize), footprint);
                    float distance = SimMath.Length(new Vector2(spot.X - middle.X, spot.Z - middle.Z));
                    if (distance < nearest && IsOpen(terrain, spot, reach, rampClearance, blocked))
                    {
                        best = terrain.OnGround(spot);
                        nearest = distance;
                    }
                }
            }
        }

        return best;
    }

    private static bool IsOpen(MapTerrain terrain, Vector3 spot, float reach, float rampClearance, NavFootprint[] blocked) =>
        terrain.IsAreaWalkable(spot, reach, reach) && terrain.IsLevelArea(spot, reach, reach) && !terrain.IsNearRamp(spot, reach, reach, rampClearance)
        && !Array.Exists(blocked, other => PlacementPreview.Overlaps(other, spot, reach, reach));
}
