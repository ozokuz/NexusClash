using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Buildings;

/// <summary>The rocks of a Map that a <see cref="RockChargeRecord"/> can blow up, by their number among its <see cref="GeneratedMap.Obstacles"/>. The match and the preview ask here, so that both say the same.</summary>
public static class Rocks
{
    /// <summary>The nearest rock that <paramref name="charge"/> could blow up from <paramref name="position"/>, or null. Those in <paramref name="gone"/> aren't there any more.</summary>
    public static int? At(RockChargeRecord charge, GeneratedMap? map, IReadOnlyCollection<int> gone, Vector3 position, Vector2 footprint)
    {
        System.ArgumentNullException.ThrowIfNull(charge);
        System.ArgumentNullException.ThrowIfNull(gone);
        int? nearest = null;
        float least = charge.Reach;
        for (int i = 0; i < (map?.Obstacles.Count ?? 0); i++)
        {
            GeneratedObstacle rock = map!.Obstacles[i];
            float away = SimMath.Max(
                SimMath.Abs(position.X - rock.GroundCenter.X) - ((footprint.X + rock.Size.X) * 0.5f),
                SimMath.Abs(position.Z - rock.GroundCenter.Z) - ((footprint.Y + rock.Size.Z) * 0.5f));
            if (IsSmallEnough(charge, rock) && away <= least && (nearest == null || away < least) && !gone.Contains(i)
                && SimMath.Abs(position.Y - rock.GroundCenter.Y) < MapTerrain.LevelHeight * 0.5f)
            {
                (nearest, least) = (i, away);
            }
        }

        return nearest;
    }

    /// <summary>Whether <paramref name="map"/> has any rock that <paramref name="charge"/> could blow up.</summary>
    public static bool HasAny(RockChargeRecord charge, GeneratedMap? map) => map?.Obstacles.Any(rock => IsSmallEnough(charge, rock)) == true;

    private static bool IsSmallEnough(RockChargeRecord charge, GeneratedObstacle rock) => SimMath.Max(rock.Size.X, rock.Size.Z) <= charge.LargestRock;

    /// <summary>The ground that <paramref name="obstacle"/> covers.</summary>
    public static NavFootprint GroundOf(GeneratedObstacle obstacle) => new(obstacle.GroundCenter, new Vector2(obstacle.Size.X, obstacle.Size.Z));
}
