using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Buildings;

/// <summary>Where a hoist can stand: with its front at the edge of a Cliff, over level ground for its foot.</summary>
public static class HoistSites
{
    /// <summary>Where the foot of a hoist at <paramref name="position"/> comes to stand; null when its front isn't at the edge of a Cliff, or there is no level ground right below it.</summary>
    public static BuildPlacement? FootOf(BuildingRecord foot, Vector3 position, Vector2 footprint, BuildRotation rotation, MapTerrain? terrain, BuildGrid grid)
    {
        System.ArgumentNullException.ThrowIfNull(foot);
        if (terrain == null)
        {
            return null;
        }

        (int x, int z) = rotation switch
        {
            BuildRotation.Deg90 => (1, 0),
            BuildRotation.Deg180 => (0, -1),
            BuildRotation.Deg270 => (-1, 0),
            _ => (0, 1),
        };
        Vector2 size = BuildGrid.FootprintOf(foot, rotation);
        Vector3 below = position + new Vector3(x * (footprint.X + size.X) * 0.5f, 0f, z * (footprint.Y + size.Y) * 0.5f);
        BuildPlacement place = grid.Near(foot, below, rotation);
        Vector3 center = terrain.OnGround(grid.CenterOf(foot, place));
        return grid.Contains(foot, place) && position.Y - center.Y > MapTerrain.MaxStepHeight && terrain.IsAreaWalkable(center, size.X * 0.5f, size.Y * 0.5f) && terrain.IsLevelArea(center, size.X * 0.5f, size.Y * 0.5f)
            ? place : null;
    }

    /// <summary>True when <paramref name="terrain"/> has more than one level, and so Cliffs.</summary>
    public static bool HasAny(MapTerrain? terrain) => terrain?.MaxLevel > 0;
}
