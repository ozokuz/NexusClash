using System.Collections.Generic;
using System.Numerics;

namespace NexusClash.Simulation.Peoples;

/// <summary>Which people is the neighbour of a place. The match and the HUD both ask here, so the card names the people that really watches.</summary>
public static class Neighbours
{
    /// <summary>The number of the one of <paramref name="homes"/> that is nearest to <paramref name="place"/>, the first of two as near; -1 when there is none.</summary>
    public static int NearestTo(Vector3 place, IEnumerable<Vector3> homes)
    {
        (int nearest, float least, int index) = (-1, float.MaxValue, 0);
        foreach (Vector3 home in homes)
        {
            float away = SimMath.DistanceSquared(home, place);
            if (away < least)
            {
                (nearest, least) = (index, away);
            }

            index++;
        }

        return nearest;
    }
}
