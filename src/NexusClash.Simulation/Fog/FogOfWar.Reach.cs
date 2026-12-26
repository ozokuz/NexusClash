using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Fog;

/// <summary>
/// Which parts of the Map a Team's sight sources could reach at all, while nothing moves. Nearly all of what a Team asks for in a long match lies far from
/// everything it has, and is answered by this without going over every source.
/// </summary>
public sealed partial class FogOfWar
{
    /// <summary>The side of a part, in metres. Longer than most footprints, shorter than most sight ranges.</summary>
    private const float PartSize = 8f;

    private bool[] _reached = [];
    private int _partsX;
    private int _partsZ;

    /// <summary>Whether <see cref="_reached"/> is of the sources that are gathered now.</summary>
    private bool _knowsReach;

    private void MarkReach(List<SightSource> sources)
    {
        if (_reached.Length == 0)
        {
            _partsX = (int)SimMath.Ceiling(Width * CellSize / PartSize) + 1;
            _partsZ = (int)SimMath.Ceiling(Height * CellSize / PartSize) + 1;
            _reached = new bool[_partsX * _partsZ];
        }

        Array.Clear(_reached);
        foreach (SightSource source in sources)
        {
            // A little more than its range, so that no rounding leaves out what stands right at its edge.
            float range = source.Range + SightSlack + 0.05f;
            (int minX, int minZ, int maxX, int maxZ) = PartsAround(source.Position, range, range);
            for (int z = minZ; z <= maxZ; z++)
            {
                Array.Fill(_reached, true, (z * _partsX) + minX, maxX - minX + 1);
            }
        }

        _knowsReach = true;
    }

    /// <summary>False when no gathered source is near enough to see any of what lies up to <paramref name="half"/> to each side of <paramref name="center"/>. True says nothing yet.</summary>
    private bool MayReach(Vector3 center, Vector2 half)
    {
        if (!_knowsReach)
        {
            return true;
        }

        (int minX, int minZ, int maxX, int maxZ) = PartsAround(center, half.X, half.Y);
        for (int z = minZ; z <= maxZ; z++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (_reached[(z * _partsX) + x])
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>What is off the Map counts to the part at its edge.</summary>
    private (int MinX, int MinZ, int MaxX, int MaxZ) PartsAround(Vector3 center, float halfX, float halfZ) => (
        PartOf(center.X - halfX - Origin.X, _partsX), PartOf(center.Z - halfZ - Origin.Y, _partsZ),
        PartOf(center.X + halfX - Origin.X, _partsX), PartOf(center.Z + halfZ - Origin.Y, _partsZ));

    private static int PartOf(float along, int parts) => SimMath.Clamp((int)SimMath.Floor(along / PartSize), 0, parts - 1);
}
