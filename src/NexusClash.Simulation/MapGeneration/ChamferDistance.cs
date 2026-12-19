using System;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// Two-pass chamfer distance over a grid of cells, in <see cref="GroundDistanceField"/> cost units
/// (10 per straight step, 14 diagonal), ignoring walkability: how far each cell is from the
/// nearest source cell. Integer maths, so it is the same on every machine.
/// </summary>
internal static class ChamferDistance
{
    /// <summary>
    /// Distance from each cell to the nearest cell where <paramref name="isSource"/> holds (0 there).
    /// With <paramref name="borderIsSource"/>, cells beyond the grid count as sources too.
    /// </summary>
    public static int[] From(int cellsX, int cellsZ, Func<int, bool> isSource, bool borderIsSource)
    {
        int[] d = new int[cellsX * cellsZ];
        for (int i = 0; i < d.Length; i++)
        {
            d[i] = isSource(i) ? 0 : int.MaxValue / 4;
        }

        Relax(d, cellsX, cellsZ, borderIsSource);
        return d;
    }

    /// <summary>Runs both chamfer passes over seeded distances <paramref name="d"/> in place.</summary>
    public static void Relax(int[] d, int cellsX, int cellsZ, bool borderIsSource)
    {
        const int straight = GroundDistanceField.StraightCost;
        const int diagonal = GroundDistanceField.DiagonalCost;
        int outside = borderIsSource ? 0 : int.MaxValue / 4;

        int At(int x, int z) => x >= 0 && z >= 0 && x < cellsX && z < cellsZ ? d[z * cellsX + x] : outside;

        for (int z = 0; z < cellsZ; z++)
        {
            for (int x = 0; x < cellsX; x++)
            {
                int i = z * cellsX + x;
                if (d[i] == 0)
                {
                    continue;
                }

                int best = d[i];
                best = SimMath.Min(best, At(x - 1, z) + straight);
                best = SimMath.Min(best, At(x, z - 1) + straight);
                best = SimMath.Min(best, At(x - 1, z - 1) + diagonal);
                best = SimMath.Min(best, At(x + 1, z - 1) + diagonal);
                d[i] = best;
            }
        }

        for (int z = cellsZ - 1; z >= 0; z--)
        {
            for (int x = cellsX - 1; x >= 0; x--)
            {
                int i = z * cellsX + x;
                if (d[i] == 0)
                {
                    continue;
                }

                int best = d[i];
                best = SimMath.Min(best, At(x + 1, z) + straight);
                best = SimMath.Min(best, At(x, z + 1) + straight);
                best = SimMath.Min(best, At(x + 1, z + 1) + diagonal);
                best = SimMath.Min(best, At(x - 1, z + 1) + diagonal);
                d[i] = best;
            }
        }
    }
}
