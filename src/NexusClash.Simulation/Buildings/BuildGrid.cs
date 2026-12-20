using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Buildings;

/// <summary>
/// The Build grid (ADR 0014): the Map's 1 m cells, the same grid as <see cref="MapTerrain"/> and
/// <see cref="FogOfWar"/>, that buildings, Construction sites and Deposits snap to. Cell (0, 0)
/// starts at <see cref="Origin"/>; X runs along world X and Z along world Z.
/// </summary>
/// <param name="CellsX">Cells across the Map (X).</param>
/// <param name="CellsZ">Cells down the Map (Z).</param>
/// <param name="Origin">The Map's corner at cell (0, 0), in world X and Z.</param>
public readonly record struct BuildGrid(int CellsX, int CellsZ, Vector2 Origin)
{
    /// <summary>A cell's side, in metres.</summary>
    public const float CellSize = MapTerrain.CellSize;

    /// <summary>
    /// A buildable one-cell footprint with no cost or limit: checking it at a cell asks whether that
    /// cell alone could take part of a building (the placement overlay's tint).
    /// </summary>
    internal static BuildingRecord CellProbe { get; } = new() { Id = new DefinitionId("build_grid_cell"), Buildable = true, WidthCells = 1, DepthCells = 1 };

    /// <summary>The grid of the match <paramref name="settings"/> start: the Map's terrain, or the Fog of war grid of a match without a Map.</summary>
    public static BuildGrid For(MatchStartSettings settings)
    {
        System.ArgumentNullException.ThrowIfNull(settings);
        if (settings.Map?.Terrain is MapTerrain terrain)
        {
            return new BuildGrid(terrain.CellsX, terrain.CellsZ, terrain.Origin);
        }

        (int width, int height, Vector2 origin) = FogOfWar.GridFor(settings.MapSize);
        return new BuildGrid(width, height, origin);
    }

    /// <summary>How many cells <paramref name="record"/>'s footprint covers along X and Z once turned by <paramref name="rotation"/>.</summary>
    public static (int X, int Z) CellsOf(BuildingRecord record, BuildRotation rotation)
    {
        System.ArgumentNullException.ThrowIfNull(record);
        return CellsOf(record.WidthCells, record.DepthCells, rotation);
    }

    /// <summary>The cells a <paramref name="widthCells"/> by <paramref name="depthCells"/> footprint covers along X and Z once turned by <paramref name="rotation"/>.</summary>
    public static (int X, int Z) CellsOf(int widthCells, int depthCells, BuildRotation rotation)
    {
        int width = SimMath.Max(1, widthCells);
        int depth = SimMath.Max(1, depthCells);
        return rotation.IsSideways() ? (depth, width) : (width, depth);
    }

    /// <summary>The ground <paramref name="record"/>'s footprint covers once turned by <paramref name="rotation"/>, X by Z in metres.</summary>
    public static Vector2 FootprintOf(BuildingRecord record, BuildRotation rotation)
    {
        (int x, int z) = CellsOf(record, rotation);
        return new Vector2(x * CellSize, z * CellSize);
    }

    /// <summary>The centre of <paramref name="record"/>'s footprint at <paramref name="placement"/>, at height 0.</summary>
    public Vector3 CenterOf(BuildingRecord record, BuildPlacement placement)
    {
        (int x, int z) = CellsOf(record, placement.Rotation);
        return new Vector3(
            Origin.X + (placement.GridX + x * 0.5f) * CellSize,
            0f,
            Origin.Y + (placement.GridZ + z * 0.5f) * CellSize);
    }

    /// <summary>The placement of <paramref name="record"/>, turned by <paramref name="rotation"/>, whose footprint centre is nearest <paramref name="center"/>.</summary>
    public BuildPlacement Near(BuildingRecord record, Vector3 center, BuildRotation rotation = BuildRotation.Deg0)
    {
        (int x, int z) = CellsOf(record, rotation);
        int gridX = (int)SimMath.Floor((center.X - Origin.X) / CellSize - x * 0.5f + 0.5f);
        int gridZ = (int)SimMath.Floor((center.Z - Origin.Y) / CellSize - z * 0.5f + 0.5f);
        return new BuildPlacement(gridX, gridZ, rotation);
    }

    /// <summary>True when every cell of <paramref name="record"/>'s footprint at <paramref name="placement"/> lies on the grid.</summary>
    public bool Contains(BuildingRecord record, BuildPlacement placement)
    {
        (int x, int z) = CellsOf(record, placement.Rotation);
        // Summed in long so a far-off GridX or GridZ from an order can't wrap round into the grid.
        return placement.GridX >= 0 && placement.GridZ >= 0
            && (long)placement.GridX + x <= CellsX && (long)placement.GridZ + z <= CellsZ;
    }

    /// <summary>
    /// The centre nearest <paramref name="center"/> at which a <paramref name="footprint"/> (X by Z,
    /// in metres, rounded to whole cells) covers whole cells: on a cell centre along an odd side, on
    /// a cell corner along an even one. The height is kept.
    /// </summary>
    public Vector3 SnapFootprint(Vector3 center, Vector2 footprint) => new(
        Snap(center.X, Origin.X, footprint.X),
        center.Y,
        Snap(center.Z, Origin.Y, footprint.Y));

    private static float Snap(float value, float origin, float size)
    {
        int cells = SimMath.Max(1, (int)SimMath.Round(size / CellSize));
        double local = (value - origin) / CellSize;
        double snapped = cells % 2 == 0 ? SimMath.Floor(local + 0.5) : SimMath.Floor(local) + 0.5;
        return origin + (float)snapped * CellSize;
    }

    /// <summary>The centre of cell (<paramref name="x"/>, <paramref name="z"/>), at height 0.</summary>
    public Vector3 CellCenter(int x, int z) => new(Origin.X + (x + 0.5f) * CellSize, 0f, Origin.Y + (z + 0.5f) * CellSize);

    /// <summary>The cell under <paramref name="world"/>; false when it is off the grid.</summary>
    public bool TryCellAt(Vector3 world, out int x, out int z)
    {
        x = (int)SimMath.Floor((world.X - Origin.X) / CellSize);
        z = (int)SimMath.Floor((world.Z - Origin.Y) / CellSize);
        return x >= 0 && z >= 0 && x < CellsX && z < CellsZ;
    }
}
