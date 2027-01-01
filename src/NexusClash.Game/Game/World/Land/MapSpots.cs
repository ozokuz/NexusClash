using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Environments;

namespace NexusClash.World.Land;

/// <summary>Where on a Map there is room for decoration, and where it is sheltered.</summary>
internal sealed class MapSpots
{
    /// <summary>How near to a Deposit, an Obstacle, a Cliff or the edge counts as sheltered, in metres.</summary>
    public const float ShelterReach = 4.5f;

    /// <summary>How far round an HQ stays free, so that its door does.</summary>
    private const float HqClearance = 1.2f;

    private readonly MapTerrain _terrain;
    private readonly Vector2[] _hqs;
    private readonly float _wornReach;
    private readonly NearestGround _taken;
    private readonly NearestGround _shelter;

    /// <param name="hqSize">How large the ground of an HQ is.</param>
    public MapSpots(GeneratedMap map, LandLook look, Vector2 hqSize)
    {
        (_terrain, _wornReach) = (map.Terrain, look.WornReach);
        _hqs = [.. Enumerable.Range(0, map.HqCount).Select(i => Flat(map.GetHqPosition((Simulation.SideId)i)))];
        Vector2 piece = Vector2.One * ((map.Fill?.FootprintCells ?? 0) * Simulation.Buildings.BuildGrid.CellSize);
        List<TakenGround> others =
        [
            .. (map.Fill?.Pieces ?? []).Select(at => new TakenGround(Flat(at), piece)),
            .. map.Clusters.SelectMany(cluster => cluster.Deposits).Select(deposit => new TakenGround(Flat(deposit), Vector2.One * LandPlan.DepositSize)),
            .. map.Obstacles.Select(rock => new TakenGround(Flat(rock.GroundCenter), new Vector2(rock.Size.X, rock.Size.Z))),
        ];
        _taken = new NearestGround([.. _hqs.Select(hq => new TakenGround(hq, hqSize + (Vector2.One * 2f * HqClearance))), .. others]);
        _shelter = new NearestGround([.. others, .. Cliffs(map.Terrain)]);
    }

    /// <summary>1 where it is <paramref name="shelter"/> metres to the nearest shelter or less than one, 0 out in the open.</summary>
    public static float Nearness(float shelter) => 1f - Mathf.SmoothStep(1f, ShelterReach, shelter);

    /// <summary>How far <paramref name="place"/> is from the nearest shelter, in metres, and no more than <see cref="ShelterReach"/>.</summary>
    public float ShelterAt(Vector2 place) => Mathf.Min(_shelter.DistanceTo(place), EdgeDistance(place));

    /// <summary>True when <paramref name="piece"/> can lie at <paramref name="place"/>: off all that stands on the Map from the start, and not where people come and go unless it may.</summary>
    public bool IsFree(LandPiece piece, Vector2 place) =>
        (piece.Definition.OnWornEarth || DistanceToHq(place) >= _wornReach) && IsOpen(place, piece.Reach) && _taken.DistanceTo(place) >= piece.Reach;

    /// <summary>How far <paramref name="place"/> is from the middle of the nearest HQ, in metres.</summary>
    public float DistanceToHq(Vector2 place) => _hqs.Min(hq => hq.DistanceTo(place));

    public static Vector2 Flat(System.Numerics.Vector3 point) => new(point.X, point.Z);

    /// <summary>The cells that a Cliff rises beside.</summary>
    private static IEnumerable<TakenGround> Cliffs(MapTerrain terrain)
    {
        for (int z = 0; z < terrain.CellsZ; z++)
        {
            for (int x = 0; x < terrain.CellsX; x++)
            {
                if (IsLevel(x, z) && (IsHigher(x + 1, z) || IsHigher(x - 1, z) || IsHigher(x, z + 1) || IsHigher(x, z - 1)))
                {
                    yield return new TakenGround(new Vector2(terrain.Origin.X + x + 0.5f, terrain.Origin.Y + z + 0.5f), Vector2.One);
                }

                bool IsHigher(int otherX, int otherZ) => IsLevel(otherX, otherZ) && terrain.LevelAt(terrain.Index(otherX, otherZ)) > terrain.LevelAt(terrain.Index(x, z));
            }
        }

        bool IsLevel(int x, int z) => terrain.IsInside(x, z) && !terrain.IsRamp(terrain.Index(x, z));
    }

    /// <summary>True when all it covers is walkable ground at one height, and no ice.</summary>
    private bool IsOpen(Vector2 place, float reach)
    {
        float? height = null;
        for (int i = 0; i < 5; i++)
        {
            Vector2 at = place + (i switch { 1 => new Vector2(reach, 0f), 2 => new Vector2(-reach, 0f), 3 => new Vector2(0f, reach), 4 => new Vector2(0f, -reach), _ => Vector2.Zero });
            if (!_terrain.TryWorldToCell(new System.Numerics.Vector3(at.X, 0f, at.Y), out int x, out int z) || !_terrain.IsWalkable(x, z) || _terrain.IsRamp(_terrain.Index(x, z)) || _terrain.IsWater(_terrain.Index(x, z)))
            {
                return false;
            }

            float here = _terrain.CellHeight(_terrain.Index(x, z));
            if (height is float first && !Mathf.IsEqualApprox(first, here))
            {
                return false;
            }

            height = here;
        }

        return true;
    }

    private float EdgeDistance(Vector2 place) =>
        _terrain.TryWorldToCell(new System.Numerics.Vector3(place.X, 0f, place.Y), out int x, out int z) ? _terrain.EdgeDistanceMeters(_terrain.Index(x, z)) : 0f;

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
