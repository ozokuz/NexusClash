using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;

using NexusClash.World;

namespace NexusClash.Tests.Shared;

/// <summary>
/// Finds open, flat base-level ground for a test to stage on, so a test doesn't depend on where
/// a particular generator version happens to put Deposits, HQs, Cliffs and Obstacles.
/// </summary>
internal static class OpenGround
{
    /// <summary>
    /// The point nearest <paramref name="preferred"/> (on a 2 m grid) whose whole square of
    /// <paramref name="clearance"/> metres around it is walkable base-level ground inside the Map,
    /// at least <paramref name="clearance"/> from every Deposit and both HQs.
    /// </summary>
    public static Vector3 Near(MatchController match, Vector3 preferred, float clearance)
    {
        GeneratedMap map = match.Map!;
        Vector3 best = preferred;
        float bestDistance = float.MaxValue;
        Vector2 half = (map.Size * 0.5f).ToGodot();
        for (float x = -half.X; x <= half.X; x += 2f)
        {
            for (float z = -half.Y; z <= half.Y; z += 2f)
            {
                Vector3 candidate = new(x, 0f, z);
                float distance = candidate.DistanceSquaredTo(preferred);
                if (distance < bestDistance && IsOpen(match, map, candidate, clearance))
                {
                    best = candidate;
                    bestDistance = distance;
                }
            }
        }

        return best;
    }

    private static bool IsOpen(MatchController match, GeneratedMap map, Vector3 center, float clearance)
    {
        if (!match.IsAreaInsideMap(center, clearance, clearance))
        {
            return false;
        }

        for (float dx = -clearance; dx <= clearance; dx += 1f)
        {
            for (float dz = -clearance; dz <= clearance; dz += 1f)
            {
                Vector3 point = center + new Vector3(dx, 0f, dz);
                if (!map.Terrain.IsWalkableAt(point.ToNumerics()) || map.Terrain.HeightAt(point.ToNumerics()) != 0f)
                {
                    return false;
                }
            }
        }

        foreach (Deposit deposit in match.Deposits)
        {
            if (deposit.GlobalPosition.DistanceTo(center) < clearance)
            {
                return false;
            }
        }

        float sqr = clearance * clearance;
        return map.PlayerHq.ToGodot().DistanceSquaredTo(center) >= sqr && map.OrangeHq.ToGodot().DistanceSquaredTo(center) >= sqr;
    }
}
