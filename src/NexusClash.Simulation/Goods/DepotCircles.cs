using System;
using System.Collections.Generic;
using System.Numerics;

namespace NexusClash.Simulation.Goods;

/// <summary>Which HQ or Depot serves a place: the one rule both the match and the picture of the circles on the ground ask.</summary>
public static class DepotCircles
{
    /// <summary>
    /// The position in <paramref name="depots"/> of the one whose circle of radius <paramref name="reach"/> serves <paramref name="place"/>:
    /// the nearest that reaches its middle, the first of equally near ones; -1 when it lies in no circle.
    /// </summary>
    /// <param name="sharing">How far each of them shares what it holds (<see cref="Definitions.SharingRecord"/>), 0 for an ordinary one. Such a one serves what it reaches before all others, and nothing else.</param>
    public static int Serving(IReadOnlyList<Vector3> depots, Vector3 place, float reach, IReadOnlyList<float> sharing)
    {
        int shared = Nearest(depots, place, i => sharing[i]);
        return shared >= 0 ? shared : Nearest(depots, place, i => sharing[i] > 0f ? -1f : reach);
    }

    private static int Nearest(IReadOnlyList<Vector3> depots, Vector3 place, Func<int, float> reachOf)
    {
        int nearest = -1;
        float closest = float.PositiveInfinity;
        for (int i = 0; i < depots.Count; i++)
        {
            float dx = depots[i].X - place.X;
            float dz = depots[i].Z - place.Z;
            float distance = (dx * dx) + (dz * dz);
            float reach = reachOf(i);
            if (reach > 0f && distance <= reach * reach && distance < closest)
            {
                (nearest, closest) = (i, distance);
            }
        }

        return nearest;
    }
}
