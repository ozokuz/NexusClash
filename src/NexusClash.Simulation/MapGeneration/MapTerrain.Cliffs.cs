using System.Collections.Generic;
using System.Numerics;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>Where a straight way over the ground meets a Cliff: for leaps, pushes and ropes, and for the player who aims one.</summary>
public sealed partial class MapTerrain
{
    /// <summary>How far apart the points looked at on a way lie, in metres.</summary>
    private const float LookStep = 0.25f;

    /// <summary>In how many directions a Cliff edge is looked for.</summary>
    private const int EdgeHeadings = 16;

    /// <summary>True when the ground on the way jumps by more than a Unit can step.</summary>
    public bool LeadsOverCliff(Vector3 from, Vector3 to)
    {
        float before = HeightAt(from);
        foreach (Vector3 point in PointsOn(from, to))
        {
            float height = HeightAt(point);
            if (SimMath.Abs(height - before) > MaxStepHeight)
            {
                return true;
            }

            before = height;
        }

        return false;
    }

    /// <summary>True when the ground within <paramref name="reach"/> of <paramref name="point"/> jumps by more than a Unit can step.</summary>
    public bool IsAtCliffEdge(Vector3 point, float reach)
    {
        for (int i = 0; i < EdgeHeadings; i++)
        {
            double angle = i * (2.0 * SimMath.Pi / EdgeHeadings);
            Vector3 heading = new((float)SimMath.Cos(angle), 0f, (float)SimMath.Sin(angle));
            if (LeadsOverCliff(point, point + (heading * reach)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The points to look at on the way from <paramref name="from"/>, which is left out, to <paramref name="to"/>.</summary>
    internal static IEnumerable<Vector3> PointsOn(Vector3 from, Vector3 to)
    {
        float length = SimMath.Sqrt(((to.X - from.X) * (to.X - from.X)) + ((to.Z - from.Z) * (to.Z - from.Z)));
        int steps = SimMath.Max(1, (int)SimMath.Ceiling(length / LookStep));
        for (int i = 1; i <= steps; i++)
        {
            yield return Vector3.Lerp(from, to, i / (float)steps);
        }
    }
}
