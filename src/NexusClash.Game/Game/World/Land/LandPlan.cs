using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Environments;

namespace NexusClash.World.Land;

/// <summary>One thing that lies or grows on the land.</summary>
/// <param name="Definition">What it is.</param>
/// <param name="Position">Where it stands on the ground.</param>
/// <param name="Yaw">How it is turned, in radians.</param>
/// <param name="Scale">How large it is.</param>
/// <param name="Distance">How far beyond the edge of the Map it stands; 0 on the Map.</param>
public readonly record struct LandPiece(LandPieceDefinition Definition, Vector3 Position, float Yaw, float Scale, float Distance)
{
    /// <summary>How far it reaches from its middle, in metres.</summary>
    public float Reach => Definition.Reach * Scale;
}

/// <summary>A rectangle on the ground that decoration keeps off, such as a building.</summary>
public readonly record struct TakenGround(Vector2 Middle, Vector2 Size)
{
    /// <summary>How far <paramref name="place"/> is from it, in metres; 0 on it.</summary>
    public float DistanceTo(Vector2 place)
    {
        Vector2 past = (place - Middle).Abs() - (Size * 0.5f);
        return new Vector2(Mathf.Max(0f, past.X), Mathf.Max(0f, past.Y)).Length();
    }
}

/// <summary>
/// Where everything that decorates a Map and the land beyond it stands. It follows from the Map, its seed and the <see cref="LandLook"/> alone, and draws no number of the
/// simulation's, so every player and every Replay sees the same land.
/// </summary>
public static class LandPlan
{
    /// <summary>How far from the middle of a Deposit its ground reaches (its footprint is 2 by 2).</summary>
    internal const float DepositSize = 2f;

    /// <summary>How far round an HQ stays free, so that its door does.</summary>
    private const float HqClearance = 1.2f;

    /// <summary>How near to a Deposit, an Obstacle or the edge counts as sheltered, in metres.</summary>
    private const float ShelterReach = 4.5f;

    /// <summary>
    /// How much higher than its distance from the edge something beyond it may be: the camera looks down at 55 degrees, so that it hides less than half a metre of the Map.
    /// </summary>
    private const float SightSlope = 1.3f;
    private const float SightSlack = 0.5f;

    /// <summary>What all of the land of <paramref name="map"/> is drawn from.</summary>
    public static int SeedOf(GeneratedMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return MapRandom.DeriveAttemptSeed(map.Seed, map.Attempt);
    }

    /// <summary>What decorates the Map itself, off everything that stands on it from the start.</summary>
    /// <param name="hqSize">How large the ground of an HQ is.</param>
    public static List<LandPiece> Decorate(GeneratedMap map, LandLook look, Vector2 hqSize)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(look);
        MapTerrain terrain = map.Terrain;
        List<TakenGround> hqs = [.. Enumerable.Range(0, map.HqCount).Select(i => new TakenGround(Flat(map.GetHqPosition((Simulation.SideId)i)), hqSize + (Vector2.One * 2f * HqClearance)))];
        List<TakenGround> others =
        [
            .. map.Clusters.SelectMany(cluster => cluster.Deposits).Select(deposit => new TakenGround(Flat(deposit), Vector2.One * DepositSize)),
            .. map.Obstacles.Select(rock => new TakenGround(Flat(rock.GroundCenter), new Vector2(rock.Size.X, rock.Size.Z))),
        ];
        NearestGround near = new([.. hqs, .. others]);
        NearestGround shelter = new(others);
        int seed = SeedOf(map);
        Vector2 size = map.Size.ToGodot();
        List<LandPiece> placed = [];
        foreach (LandPieceDefinition definition in look.Decoration)
        {
            MapRandom random = new(LandNoise.Salt(seed, definition.Piece));
            int tries = Mathf.RoundToInt(size.X * size.Y * definition.PerHundred / 100f);
            for (int i = 0; i < tries; i++)
            {
                // Every try takes the same numbers, whatever comes of it.
                Vector2 place = new((float)random.Range(-0.5, 0.5) * size.X, (float)random.Range(-0.5, 0.5) * size.Y);
                float yaw = (float)random.Range(0.0, Mathf.Tau);
                float scale = (float)random.Range(definition.Scale.X, definition.Scale.Y);
                double luck = random.NextDouble();
                LandPiece piece = new(definition, Vector3.Zero, yaw, scale, 0f);
                if ((!definition.OnWornEarth && hqs.Any(hq => hq.Middle.DistanceTo(place) < look.WornReach)) || !IsOpen(terrain, place, piece.Reach) || near.DistanceTo(place) < piece.Reach || luck >= Chance(definition, place, seed, shelter.DistanceTo(place), EdgeDistance(terrain, place)))
                {
                    continue;
                }

                System.Numerics.Vector3 ground = terrain.OnGround(new System.Numerics.Vector3(place.X, 0f, place.Y));
                placed.Add(piece with { Position = ground.ToGodot() });
            }
        }

        return placed;
    }

    /// <summary>What stands beyond the Map, low near its edge and higher further out.</summary>
    /// <param name="heightOf">How high a kind is at scale 1.</param>
    public static List<LandPiece> Surround(GeneratedMap map, LandLook look, LandShape shape, Func<LandPieceDefinition, float> heightOf)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(look);
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentNullException.ThrowIfNull(heightOf);
        int seed = SeedOf(map);
        List<LandPiece> placed = [];
        foreach (LandPieceDefinition definition in look.Scenery)
        {
            MapRandom random = new(LandNoise.Salt(seed, $"beyond {definition.Piece} {definition.Beyond.X}"));
            float height = heightOf(definition);
            Vector2 size = map.Size.ToGodot() + (Vector2.One * 2f * definition.Beyond.Y);
            int tries = Mathf.RoundToInt(size.X * size.Y * definition.PerHundred / 100f);
            for (int i = 0; i < tries; i++)
            {
                Vector2 place = new((float)random.Range(-0.5, 0.5) * size.X, (float)random.Range(-0.5, 0.5) * size.Y);
                float yaw = (float)random.Range(0.0, Mathf.Tau);
                float scale = (float)random.Range(definition.Scale.X, definition.Scale.Y);
                double luck = random.NextDouble();
                float distance = shape.DistanceAt(place);
                if (distance < definition.Beyond.X || distance > definition.Beyond.Y || distance <= 0f
                    || luck >= Chance(definition, place, seed, ShelterReach, ShelterReach) * Mathf.Lerp(1f, 0.45f, distance / definition.Beyond.Y))
                {
                    continue;
                }

                float ground = shape.HeightAt(place);
                float room = Mathf.Min((distance * SightSlope) + SightSlack - (ground - LowestLevel(map.Terrain, shape, place, distance)), LandShape.Ceiling - ground);
                float fitting = Mathf.Min(scale, room / height);
                if (fitting < definition.Scale.X * 0.6f || distance < definition.Reach * fitting)
                {
                    continue;
                }

                placed.Add(new LandPiece(definition, new Vector3(place.X, ground - (0.06f * fitting), place.Y), yaw, fitting, distance));
            }
        }

        return placed;
    }

    /// <summary>True when all it covers is walkable ground at one height.</summary>
    private static bool IsOpen(MapTerrain terrain, Vector2 place, float reach)
    {
        float? height = null;
        for (int i = 0; i < 5; i++)
        {
            Vector2 at = place + (i switch { 1 => new Vector2(reach, 0f), 2 => new Vector2(-reach, 0f), 3 => new Vector2(0f, reach), 4 => new Vector2(0f, -reach), _ => Vector2.Zero });
            if (!terrain.TryWorldToCell(new System.Numerics.Vector3(at.X, 0f, at.Y), out int x, out int z) || !terrain.IsWalkable(x, z) || terrain.IsRamp(terrain.Index(x, z)))
            {
                return false;
            }

            float here = terrain.CellHeight(terrain.Index(x, z));
            if (height is float first && !Mathf.IsEqualApprox(first, here))
            {
                return false;
            }

            height = here;
        }

        return true;
    }

    private static float EdgeDistance(MapTerrain terrain, Vector2 place) =>
        terrain.TryWorldToCell(new System.Numerics.Vector3(place.X, 0f, place.Y), out int x, out int z) ? terrain.EdgeDistanceMeters(terrain.Index(x, z)) : 0f;

    private static float Chance(LandPieceDefinition definition, Vector2 place, int seed, float shelter, float edge)
    {
        float patch = Mathf.SmoothStep(-0.25f, 0.35f, LandNoise.Hills(place.X / definition.ClumpSize, place.Y / definition.ClumpSize, seed + (int)(definition.ClumpSize * 10f)));
        float near = 1f - Mathf.SmoothStep(1f, ShelterReach, Mathf.Min(shelter, edge));
        return Mathf.Lerp(1f, patch, definition.Clump) * Mathf.Lerp(1f, near, definition.Sheltered);
    }

    private static float LowestLevel(MapTerrain terrain, LandShape shape, Vector2 place, float distance)
    {
        // The ground of the Map where it is nearest: towards where the distance falls.
        Vector2 slope = new(shape.DistanceAt(place + Vector2.Right) - shape.DistanceAt(place + Vector2.Left), shape.DistanceAt(place + Vector2.Down) - shape.DistanceAt(place + Vector2.Up));
        Vector2 edge = slope.LengthSquared() > 0.0001f ? place - (slope.Normalized() * (distance + 0.7f)) : place;
        return terrain.TryWorldToCell(new System.Numerics.Vector3(edge.X, 0f, edge.Y), out int x, out int z) && terrain.IsInside(x, z) ? terrain.CellHeight(terrain.Index(x, z)) : 0f;
    }

    private static Vector2 Flat(System.Numerics.Vector3 point) => new(point.X, point.Z);

    /// <summary>Which of many rectangles is nearest, asked of only those close by.</summary>
    private sealed class NearestGround
    {
        private const float Bucket = 8f;
        private readonly Dictionary<Vector2I, List<TakenGround>> _near = [];

        public NearestGround(IEnumerable<TakenGround> taken)
        {
            foreach (TakenGround ground in taken)
            {
                Vector2 reach = (ground.Size * 0.5f) + (Vector2.One * ShelterReach);
                Vector2I low = BucketOf(ground.Middle - reach);
                Vector2I high = BucketOf(ground.Middle + reach);
                for (int z = low.Y; z <= high.Y; z++)
                {
                    for (int x = low.X; x <= high.X; x++)
                    {
                        Vector2I bucket = new(x, z);
                        if (!_near.TryGetValue(bucket, out List<TakenGround>? here))
                        {
                            _near[bucket] = here = [];
                        }

                        here.Add(ground);
                    }
                }
            }
        }

        /// <summary>In metres, and no more than <see cref="ShelterReach"/>.</summary>
        public float DistanceTo(Vector2 place)
        {
            float least = ShelterReach;
            if (_near.TryGetValue(BucketOf(place), out List<TakenGround>? here))
            {
                foreach (TakenGround ground in here)
                {
                    least = Mathf.Min(least, ground.DistanceTo(place));
                }
            }

            return least;
        }

        private static Vector2I BucketOf(Vector2 place) => new(Mathf.FloorToInt(place.X / Bucket), Mathf.FloorToInt(place.Y / Bucket));
    }
}
