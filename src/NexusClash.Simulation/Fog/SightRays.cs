using System.Collections.Generic;

namespace NexusClash.Simulation.Fog;

/// <summary>
/// Straight lines from the middle of a cell to all sides, as the cells they cross and how much of each, that together cross every cell up to <see cref="Reach"/> cells away.
/// </summary>
internal sealed class SightRays
{
    /// <summary>One cell on a line, counted from that of the eyes, with its place in the bits of a <see cref="FillShade"/> and how far the line goes through it.</summary>
    public readonly record struct Step(short X, short Z, int Bit, float Metres);

    private readonly Step[] _steps;

    private SightRays(int reach, Step[] steps, int[] ends)
    {
        Reach = reach;
        _steps = steps;
        Ends = ends;
    }

    public int Reach { get; }

    /// <summary>How many cells the square is wide that holds them all.</summary>
    public int Side => (2 * Reach) + 1;

    /// <summary>The steps of all lines, one line after the other, each from the eyes outwards.</summary>
    public System.ReadOnlySpan<Step> Steps => _steps;

    /// <summary>Where in <see cref="Steps"/> each line ends and the next begins.</summary>
    public int[] Ends { get; }

    public static SightRays Create(int reach)
    {
        List<Step> steps = [];
        List<int> ends = [];
        HashSet<(int, int)> crossed = [(0, 0)];
        // The outermost cells first: their lines cross nearly all others.
        for (int isInside = 0; isInside < 2; isInside++)
        {
            for (int z = -reach; z <= reach; z++)
            {
                for (int x = -reach; x <= reach; x++)
                {
                    bool isOutermost = IsWithin(x, z) && (!IsWithin(x + SimMath.Sign(x), z) || !IsWithin(x, z + SimMath.Sign(z)));
                    if (isInside == 0 ? isOutermost : IsWithin(x, z) && !crossed.Contains((x, z)))
                    {
                        AddLine(x, z);
                    }
                }
            }
        }

        return new SightRays(reach, [.. steps], [.. ends]);

        bool IsWithin(int x, int z) => (x * x) + (z * z) <= reach * reach;

        void AddLine(int toX, int toZ)
        {
            float length = SimMath.Sqrt((toX * toX) + (toZ * toZ));
            int acrossX = SimMath.Abs(toX);
            int acrossZ = SimMath.Abs(toZ);
            int x = 0;
            int z = 0;
            float at = 0f;
            while (x != acrossX || z != acrossZ)
            {
                // The line leaves this cell where it is half a cell beyond its middle, one way or the other, or both at a corner.
                float nextX = acrossX == 0 ? float.PositiveInfinity : (x + 0.5f) / acrossX;
                float nextZ = acrossZ == 0 ? float.PositiveInfinity : (z + 0.5f) / acrossZ;
                float next = SimMath.Min(nextX, nextZ);
                Add(x, z, next - at);
                at = next;
                bool isCorner = SimMath.Abs(nextX - nextZ) < 1e-5f;
                x += nextX <= nextZ || isCorner ? 1 : 0;
                z += nextZ < nextX || isCorner ? 1 : 0;
            }

            Add(x, z, 1f - at);
            ends.Add(steps.Count);

            void Add(int cellX, int cellZ, float share)
            {
                // The eyes see out of the cell they are on.
                if (cellX == 0 && cellZ == 0)
                {
                    return;
                }

                int signedX = toX < 0 ? -cellX : cellX;
                int signedZ = toZ < 0 ? -cellZ : cellZ;
                crossed.Add((signedX, signedZ));
                steps.Add(new Step((short)signedX, (short)signedZ, ((signedZ + reach) * ((2 * reach) + 1)) + signedX + reach, share * length * FogOfWar.CellSize));
            }
        }
    }

    /// <summary>Sets the bit of a cell, counted from that of the eyes.</summary>
    public void Mark(ulong[] seen, int x, int z)
    {
        int bit = ((z + Reach) * Side) + x + Reach;
        seen[bit >> 6] |= 1UL << (bit & 63);
    }
}
