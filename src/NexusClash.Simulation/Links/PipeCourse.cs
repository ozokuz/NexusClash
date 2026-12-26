using System.Collections.Generic;
using System.Numerics;

namespace NexusClash.Simulation.Links;

/// <summary>Where a pipe runs: along X first, then along Z, with one turn at most.</summary>
public static class PipeCourse
{
    /// <summary>The start, the turn if there is one, and the end.</summary>
    public static IReadOnlyList<Vector3> Corners(Vector3 from, Vector3 to)
    {
        bool isStraight = SimMath.Abs(from.X - to.X) < 0.5f || SimMath.Abs(from.Z - to.Z) < 0.5f;
        return isStraight ? [from, to] : [from, new Vector3(to.X, from.Y, from.Z), to];
    }
}
