namespace NexusClash.Simulation.MapGeneration;

/// <summary>A rectangle of grid cells: <see cref="MinX"/> and <see cref="MinZ"/> inclusive, <see cref="EndX"/> and <see cref="EndZ"/> exclusive.</summary>
public readonly record struct CellRect(int MinX, int MinZ, int SizeX, int SizeZ)
{
    public int EndX => MinX + SizeX;
    public int EndZ => MinZ + SizeZ;

    /// <summary>This rectangle with <paramref name="cells"/> more cells on every side.</summary>
    public CellRect Grow(int cells) => new(MinX - cells, MinZ - cells, SizeX + cells * 2, SizeZ + cells * 2);

    public bool Contains(int x, int z) => x >= MinX && z >= MinZ && x < EndX && z < EndZ;
}
