using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Power;

/// <summary>What turns a drive that needs no fuel. Sent as numbers: append only.</summary>
public enum DriveSpot : byte
{
    None = 0,
    Water = 1,
    Wind = 2,
    Steam = 3,
}

/// <summary>Finds what would turn a drive at a place, for the match and for a preview from a view alike.</summary>
internal static class DriveSpots
{
    /// <summary>How far from the middle of a building <paramref name="length"/> metres long the middle of a Deposit <paramref name="depositLength"/> long can be and still turn its <paramref name="drive"/>.</summary>
    public static float ReachOf(DriveRecord drive, float length, float depositLength) => (drive.SpotReachCells * MapTerrain.CellSize) + ((length + depositLength) * 0.5f);

    /// <summary>The first of the <paramref name="drive"/>'s spots there is at <paramref name="place"/>; none when it has nothing to turn it.</summary>
    /// <param name="terrain">The Map's ground; null for a match without one, which is flat.</param>
    /// <param name="deposits">The Deposits to go by.</param>
    public static DriveSpot At(DriveRecord drive, MapTerrain? terrain, NavFootprint place, IEnumerable<(DefinitionId Good, Vector3 Position)> deposits, Vector2 depositFootprint)
    {
        float reach = drive.SpotReachCells * MapTerrain.CellSize;
        foreach (DriveSpotRecord spot in drive.Spots)
        {
            if (spot.Beside is not DefinitionId good)
            {
                if (terrain != null && IsAboveCliff(terrain, place, reach))
                {
                    return spot.Kind;
                }

                continue;
            }

            foreach ((DefinitionId lies, Vector3 at) in deposits)
            {
                if (lies == good && GapBetween(place, new NavFootprint(at, depositFootprint)) <= reach)
                {
                    return spot.Kind;
                }
            }
        }

        return DriveSpot.None;
    }

    private static float GapBetween(NavFootprint a, NavFootprint b)
    {
        float x = SimMath.Max(0f, SimMath.Abs(a.Center.X - b.Center.X) - ((a.Size.X + b.Size.X) * 0.5f));
        float z = SimMath.Max(0f, SimMath.Abs(a.Center.Z - b.Center.Z) - ((a.Size.Y + b.Size.Y) * 0.5f));
        return SimMath.Max(x, z);
    }

    /// <summary>True when the ground within <paramref name="reach"/> of the footprint lies lower somewhere, and not down a Ramp.</summary>
    private static bool IsAboveCliff(MapTerrain terrain, NavFootprint place, float reach)
    {
        int level = terrain.LevelAt(place.Center);
        float halfX = (place.Size.X * 0.5f) + reach - (MapTerrain.CellSize * 0.5f);
        float halfZ = (place.Size.Y * 0.5f) + reach - (MapTerrain.CellSize * 0.5f);
        for (float x = -halfX; level > 0 && x <= halfX; x += MapTerrain.CellSize)
        {
            for (float z = -halfZ; z <= halfZ; z += MapTerrain.CellSize)
            {
                if (terrain.TryWorldToCell(place.Center + new Vector3(x, 0f, z), out int cellX, out int cellZ)
                    && terrain.Index(cellX, cellZ) is var cell && terrain.LevelAt(cell) < level && !terrain.IsRamp(cell))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
