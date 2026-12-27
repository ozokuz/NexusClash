using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Environments;

namespace NexusClash.World.Land;

/// <summary>A place on the Map where things lie or grow together.</summary>
/// <param name="Radius">How far it reaches from its middle, in metres, where it is neither long nor narrow.</param>
/// <param name="Stretch">How much longer than wide it is.</param>
/// <param name="Yaw">Which way it is long, in radians.</param>
/// <param name="Seed">What its ragged rim follows from.</param>
public readonly record struct LandGroup(LandGroupDefinition Definition, Vector2 Middle, float Radius, float Stretch, float Yaw, int Seed)
{
    /// <summary>How far in and out its rim goes, for its radius.</summary>
    private const float Raggedness = 0.45f;

    /// <summary>How far from its middle any of it can be, in metres.</summary>
    public float Reach => Radius * Mathf.Sqrt(Stretch) * 1.15f;

    /// <summary>Where <paramref name="place"/> is in it: 0 in the middle, 1 at the rim and more outside.</summary>
    public float DepthAt(Vector2 place)
    {
        Vector2 from = (place - Middle).Rotated(-Yaw);
        float longer = Mathf.Sqrt(Stretch);
        float round = new Vector2(from.X / longer, from.Y * longer).Length() / Radius;
        return round * (1f + (LandNoise.Hills(place.X / 2.8f, place.Y / 2.8f, Seed) * Raggedness));
    }

    /// <summary>How likely <paramref name="piece"/> is to be at <paramref name="place"/>, which thins out towards where it ends.</summary>
    public float ShareOf(LandPieceDefinition piece, Vector2 place)
    {
        const float soft = 0.16f;
        float depth = DepthAt(place);
        float inside = piece.Within.X <= 0f ? 1f : Mathf.SmoothStep(piece.Within.X - soft, piece.Within.X + soft, depth);
        return inside * (1f - Mathf.SmoothStep(piece.Within.Y - soft, piece.Within.Y + soft, depth));
    }
}

/// <summary>Where the groups of a <see cref="LandLook"/> lie on a Map. It follows from the Map and its seed alone, as everything of <see cref="LandPlan"/> does.</summary>
public static class LandGroups
{
    /// <summary>How many places are tried for each group, on average, before the Map counts as full.</summary>
    private const int Tries = 14;

    public static List<LandGroup> Place(GeneratedMap map, LandLook look)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(look);
        MapSpots spots = new(map, look, Vector2.Zero);
        int seed = LandPlan.SeedOf(map);
        Vector2 size = map.Size.ToGodot();
        List<LandGroup> placed = [];
        foreach (LandGroupDefinition kind in look.Groups)
        {
            int own = LandNoise.Salt(seed, $"group {kind.Name}");
            MapRandom random = new(own);
            foreach (GeneratedCluster cluster in map.Clusters.Where(cluster => kind.AroundGoods.Contains(cluster.Good.Value)))
            {
                Vector2[] deposits = [.. cluster.Deposits.Select(MapSpots.Flat)];
                Vector2 middle = deposits.Aggregate(Vector2.Zero, (sum, deposit) => sum + deposit) / deposits.Length;
                float reach = deposits.Max(deposit => deposit.DistanceTo(middle));
                placed.Add(new LandGroup(kind, middle, reach + (float)random.Range(kind.Radius.X, kind.Radius.Y), 1f, 0f, own));
            }

            int wanted = Mathf.RoundToInt(size.X * size.Y * kind.PerThousand / 1000f);
            for (int tries = wanted * Tries; tries > 0 && wanted > 0; tries--)
            {
                Vector2 middle = new((float)random.Range(-0.5, 0.5) * size.X, (float)random.Range(-0.5, 0.5) * size.Y);
                LandGroup group = new(kind, middle, (float)random.Range(kind.Radius.X, kind.Radius.Y), (float)random.Range(1.0, Math.Max(1f, kind.Stretch)), (float)random.Range(0.0, Mathf.Pi), own);
                double luck = random.NextDouble();
                if (luck < Mathf.Lerp(1f, MapSpots.Nearness(spots.ShelterAt(middle) - (group.Radius * 0.5f)), kind.Sheltered)
                    && spots.DistanceToHq(middle) >= look.WornReach + (group.Radius * 0.6f)
                    && placed.All(other => other.Middle.DistanceTo(middle) >= other.Radius + group.Radius + kind.Apart))
                {
                    placed.Add(group);
                    wanted--;
                }
            }
        }

        return placed;
    }
}
