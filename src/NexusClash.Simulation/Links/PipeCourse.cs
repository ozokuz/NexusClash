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

    /// <summary>Places along the course, its corners among them and no two next to each other more than <paramref name="step"/> apart.</summary>
    public static IEnumerable<Vector3> Places(Vector3 from, Vector3 to, float step)
    {
        IReadOnlyList<Vector3> corners = Corners(from, to);
        yield return corners[0];
        for (int leg = 1; leg < corners.Count; leg++)
        {
            Vector3 way = corners[leg] - corners[leg - 1];
            int steps = SimMath.Max(1, (int)SimMath.Ceiling(way.Length() / step));
            for (int i = 1; i <= steps; i++)
            {
                yield return i == steps ? corners[leg] : corners[leg - 1] + (way * i / steps);
            }
        }
    }
}
