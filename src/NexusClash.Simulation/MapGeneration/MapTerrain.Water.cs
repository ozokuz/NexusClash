using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>The frozen water of a Map (<see cref="Definitions.FrozenWaterRecord"/>), cell by cell. It is ground like any other to whoever looks for a way; the match slows who walks on it and lets nothing be built there.</summary>
public sealed partial class MapTerrain
{
    private bool[]? _water;

    /// <summary>True when the Map has any.</summary>
    public bool HasWater => _water != null;

    public bool IsWater(int index) => _water?[index] == true;

    /// <summary>True when <paramref name="world"/> lies on it.</summary>
    public bool IsWaterAt(Vector3 world) => _water != null && TryWorldToCell(world, out int x, out int z) && _water[Index(x, z)];

    /// <summary>True when any of it lies under the rectangle that reaches so far from <paramref name="center"/>.</summary>
    public bool TouchesWater(Vector3 center, float halfX, float halfZ)
    {
        if (_water == null)
        {
            return false;
        }

        CellRange(center, halfX, halfZ, out int minX, out int maxX, out int minZ, out int maxZ);
        for (int z = SimMath.Max(0, minZ); z <= SimMath.Min(CellsZ - 1, maxZ); z++)
        {
            for (int x = SimMath.Max(0, minX); x <= SimMath.Min(CellsX - 1, maxX); x++)
            {
                if (_water[Index(x, z)])
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal void SetWater(int index) => (_water ??= new bool[CellCount])[index] = true;
}
