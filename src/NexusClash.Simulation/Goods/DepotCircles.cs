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
    public static int Serving(IReadOnlyList<Vector3> depots, Vector3 place, float reach)
    {
        int nearest = -1;
        float closest = reach * reach;
        for (int i = 0; i < depots.Count; i++)
        {
            float dx = depots[i].X - place.X;
            float dz = depots[i].Z - place.Z;
            float distance = (dx * dx) + (dz * dz);
            if (distance < closest || (nearest < 0 && distance <= closest))
            {
                (nearest, closest) = (i, distance);
            }
        }

        return nearest;
    }
}
