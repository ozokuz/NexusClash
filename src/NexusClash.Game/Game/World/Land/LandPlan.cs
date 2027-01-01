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
/// <param name="Yaw">How far its sides are turned from those of the Map, in radians.</param>
public readonly record struct TakenGround(Vector2 Middle, Vector2 Size, float Yaw = 0f)
{
    /// <summary>A strip <paramref name="width"/> metres wide from one place to another, such as a river.</summary>
    public static TakenGround Between(Vector2 from, Vector2 to, float width) =>
        new((from + to) * 0.5f, new Vector2(width, from.DistanceTo(to)), Vector2.Down.AngleTo(to - from));

    /// <summary>How far it reaches from its middle along the sides of the Map, in metres.</summary>
    public Vector2 Reach
    {
        get
        {
            (float across, float along) = (Mathf.Abs(Mathf.Cos(Yaw)), Mathf.Abs(Mathf.Sin(Yaw)));
            return new Vector2((Size.X * across) + (Size.Y * along), (Size.X * along) + (Size.Y * across)) * 0.5f;
        }
    }

    /// <summary>How far <paramref name="place"/> is from it, in metres; 0 on it.</summary>
    public float DistanceTo(Vector2 place)
    {
        Vector2 past = (place - Middle).Rotated(-Yaw).Abs() - (Size * 0.5f);
        return new Vector2(Mathf.Max(0f, past.X), Mathf.Max(0f, past.Y)).Length();
    }
}

/// <summary>
/// Where everything that decorates a Map and the land beyond it stands. It follows from the Map, its seed and the <see cref="LandLook"/> alone, and draws no number of the
/// simulation's, so every player and every Replay sees the same land.
/// </summary>
public static class LandPlan
{
    /// <summary>How wide the ground of a Deposit in a Cluster is.</summary>
    internal const float DepositSize = 2f;

    /// <summary>
    /// How much higher than its distance from the edge something beyond it may be: the camera looks down at 55 degrees, so that it hides less than half a metre of the Map.
    /// </summary>
    private const float SightSlope = 1.3f;
    private const float SightSlack = 0.5f;

    /// <summary>From how far beyond the edge to how far what lies on the Map goes on, in metres.</summary>
    private static readonly Vector2 _runningOn = new(0.1f, 12f);

    /// <summary>What all of the land of <paramref name="map"/> is drawn from.</summary>
    public static int SeedOf(GeneratedMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return MapRandom.DeriveAttemptSeed(map.Seed, map.Attempt);
    }

    /// <summary>What decorates the Map itself, off everything that stands on it from the start: first what lies all over it, then its groups.</summary>
    /// <param name="hqSize">How large the ground of an HQ is.</param>
    public static List<LandPiece> Decorate(GeneratedMap map, LandLook look, Vector2 hqSize)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(look);
        MapSpots spots = new(map, look, hqSize);
        int seed = SeedOf(map);
        Vector2 size = map.Size.ToGodot();
        List<LandPiece> placed = [];
        foreach (LandPieceDefinition definition in look.Decoration)
        {
            MapRandom random = new(LandNoise.Salt(seed, definition.Piece));
            Scatter(definition, random, size, size.X * size.Y, place => place, _ => 1f);
        }

        ILookup<LandGroupDefinition, LandGroup> groups = LandGroups.Place(map, look).ToLookup(group => group.Definition);
        foreach (LandGroupDefinition kind in look.Groups)
        {
            for (int i = 0; i < kind.Pieces.Length; i++)
            {
                LandPieceDefinition definition = kind.Pieces[i];
                MapRandom random = new(LandNoise.Salt(seed, $"{kind.Name} {i} {definition.Piece}"));
                foreach (LandGroup group in groups[kind])
                {
                    Scatter(definition, random, Vector2.One * 2f * group.Reach, 4f * group.Reach * group.Reach, place => group.Middle + place, place => group.ShareOf(definition, place));
                }
            }
        }

        return placed;

        void Scatter(LandPieceDefinition definition, MapRandom random, Vector2 over, float area, Func<Vector2, Vector2> placeOf, Func<Vector2, float> share)
        {
            int tries = Mathf.RoundToInt(area * definition.PerHundred / 100f);
            for (int i = 0; i < tries; i++)
            {
                (Vector2 middle, float yaw, float scale, double luck) = Try(definition, random, over);
                Vector2 place = placeOf(middle);
                float here = share(place);
                LandPiece piece = new(definition, Vector3.Zero, yaw, scale, 0f);
                if (here > 0f && spots.IsFree(piece, place) && luck < here * Chance(definition, place, seed, spots.ShelterAt(place)))
                {
                    placed.Add(piece with { Position = map.Terrain.OnGround(new System.Numerics.Vector3(place.X, 0f, place.Y)).ToGodot() });
                }
            }
        }
    }

    /// <summary>What stands beyond the Map, low near its edge and higher further out.</summary>
    /// <param name="heightOf">How high a kind is at scale 1.</param>
    /// <param name="isTaken">True where something else stands out there, such as rock that runs on.</param>
    public static List<LandPiece> Surround(GeneratedMap map, LandLook look, LandShape shape, Func<LandPieceDefinition, float> heightOf, Func<Vector2, bool> isTaken)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(look);
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentNullException.ThrowIfNull(heightOf);
        ArgumentNullException.ThrowIfNull(isTaken);
        int seed = SeedOf(map);
        List<LandPiece> placed = [];
        foreach (LandPieceDefinition definition in look.Scenery)
        {
            Scatter(definition, definition.Beyond, $"beyond {definition.Piece} {definition.Beyond.X}");
        }

        foreach (LandPieceDefinition definition in look.Decoration)
        {
            Scatter(definition, _runningOn, $"running on {definition.Piece}");
        }

        return placed;

        void Scatter(LandPieceDefinition definition, Vector2 beyond, string salt)
        {
            MapRandom random = new(LandNoise.Salt(seed, salt));
            float height = heightOf(definition);
            Vector2 size = map.Size.ToGodot() + (Vector2.One * 2f * beyond.Y);
            int tries = Mathf.RoundToInt(size.X * size.Y * definition.PerHundred / 100f);
            for (int i = 0; i < tries; i++)
            {
                (Vector2 place, float yaw, float scale, double luck) = Try(definition, random, size);
                float distance = shape.DistanceAt(place);
                if (distance < beyond.X || distance > beyond.Y || distance <= 0f
                    || luck >= Chance(definition, place, seed, MapSpots.ShelterReach) * Mathf.Lerp(1f, 0.45f, distance / beyond.Y)
                    || isTaken(place))
                {
                    continue;
                }

                float ground = shape.HeightAt(place);
                float room = Mathf.Min((distance * SightSlope) + SightSlack - (ground - LowestLevel(map.Terrain, shape, place, distance)), shape.Ceiling - ground);
                float fitting = Mathf.Min(scale, room / height);
                if (fitting < definition.Scale.X * 0.6f || distance < definition.Reach * fitting)
                {
                    continue;
                }

                placed.Add(new LandPiece(definition, new Vector3(place.X, ground - (Mathf.Max(0.06f, height * 0.025f) * fitting), place.Y), yaw, fitting, distance));
            }
        }
    }

    /// <summary>Where a piece may come to stand within <paramref name="size"/> round the middle, and how. Every try takes the same numbers, whatever comes of it.</summary>
    private static (Vector2 Place, float Yaw, float Scale, double Luck) Try(LandPieceDefinition definition, MapRandom random, Vector2 size) =>
    (
        new Vector2((float)random.Range(-0.5, 0.5) * size.X, (float)random.Range(-0.5, 0.5) * size.Y),
        (float)random.Range(0.0, Mathf.Tau),
        (float)random.Range(definition.Scale.X, definition.Scale.Y),
        random.NextDouble()
    );

    private static float Chance(LandPieceDefinition definition, Vector2 place, int seed, float shelter)
    {
        float patch = Mathf.SmoothStep(-0.25f, 0.35f, LandNoise.Hills(place.X / definition.ClumpSize, place.Y / definition.ClumpSize, seed + (int)(definition.ClumpSize * 10f)));
        float near = MapSpots.Nearness(shelter);
        return Mathf.Lerp(1f, patch, definition.Clump) * Mathf.Lerp(1f, near, definition.Sheltered);
    }

    private static float LowestLevel(MapTerrain terrain, LandShape shape, Vector2 place, float distance)
    {
        // The ground of the Map where it is nearest: towards where the distance falls.
        Vector2 slope = new(shape.DistanceAt(place + Vector2.Right) - shape.DistanceAt(place + Vector2.Left), shape.DistanceAt(place + Vector2.Down) - shape.DistanceAt(place + Vector2.Up));
        Vector2 edge = slope.LengthSquared() > 0.0001f ? place - (slope.Normalized() * (distance + 0.7f)) : place;
        return terrain.TryWorldToCell(new System.Numerics.Vector3(edge.X, 0f, edge.Y), out int x, out int z) && terrain.IsInside(x, z) ? terrain.CellHeight(terrain.Index(x, z)) : 0f;
    }
}
