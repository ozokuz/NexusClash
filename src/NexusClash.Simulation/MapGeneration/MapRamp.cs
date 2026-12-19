using System;

using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// A Ramp: a rectangle of cells sloping from <see cref="LowLevel"/> up to the next Elevation level,
/// climbing towards <see cref="Uphill"/>. Its low end opens onto ground of the low level and its
/// high end onto ground of the level above; its sides are Cliffs. Robots move between levels only
/// over Ramps. Cell coordinates are those of the <see cref="MapTerrain"/> it belongs to.
/// </summary>
public sealed record MapRamp(int LowLevel, int MinX, int MinZ, int SizeX, int SizeZ, RampUphill Uphill)
{
    public int HighLevel => LowLevel + 1;

    /// <summary>How many cells the Ramp runs from its low end to its high end.</summary>
    public int Length => Uphill is RampUphill.PlusX or RampUphill.MinusX ? SizeX : SizeZ;

    /// <summary>How many cells wide the Ramp is across its slope.</summary>
    public int Width => Uphill is RampUphill.PlusX or RampUphill.MinusX ? SizeZ : SizeX;

    /// <summary>Grid step (dx, dz) one cell uphill.</summary>
    public (int X, int Z) UphillStep => Uphill switch
    {
        RampUphill.PlusX => (1, 0),
        RampUphill.MinusX => (-1, 0),
        RampUphill.PlusZ => (0, 1),
        _ => (0, -1)
    };

    public bool Contains(int x, int z) => x >= MinX && z >= MinZ && x < MinX + SizeX && z < MinZ + SizeZ;

    /// <summary>
    /// Ground height on the Ramp at <paramref name="world"/>'s X and Z: the low level's height at
    /// the low end rising evenly to the high level's at the high end (clamped to the Ramp).
    /// </summary>
    public float HeightAt(MapTerrain terrain, Vector3 world)
    {
        Vector2 origin = terrain.Origin;
        float cell = MapTerrain.CellSize;
        float progress = Uphill switch
        {
            RampUphill.PlusX => (world.X - (origin.X + MinX * cell)) / (SizeX * cell),
            RampUphill.MinusX => (origin.X + (MinX + SizeX) * cell - world.X) / (SizeX * cell),
            RampUphill.PlusZ => (world.Z - (origin.Y + MinZ * cell)) / (SizeZ * cell),
            _ => (origin.Y + (MinZ + SizeZ) * cell - world.Z) / (SizeZ * cell)
        };
        return (LowLevel + SimMath.Clamp(progress, 0f, 1f)) * MapTerrain.LevelHeight;
    }

    /// <summary>The centre of the low-level cell just beyond the Ramp's low end, on the ground.</summary>
    public Vector3 BottomLanding(MapTerrain terrain) => Landing(terrain, -1);

    /// <summary>The centre of the high-level cell just beyond the Ramp's high end, on the ground.</summary>
    public Vector3 TopLanding(MapTerrain terrain) => Landing(terrain, Length);

    private Vector3 Landing(MapTerrain terrain, int along)
    {
        (int ux, int uz) = UphillStep;
        int lowX = ux < 0 ? MinX + SizeX - 1 : MinX;
        int lowZ = uz < 0 ? MinZ + SizeZ - 1 : MinZ;
        int across = Width / 2;
        int x = ux != 0 ? lowX + ux * along : MinX + across;
        int z = uz != 0 ? lowZ + uz * along : MinZ + across;
        return terrain.GroundPoint(terrain.Index(x, z));
    }
}
