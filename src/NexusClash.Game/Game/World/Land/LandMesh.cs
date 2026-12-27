using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Environments;

namespace NexusClash.World.Land;

/// <summary>
/// The ground as it is drawn: flat facets in the colours of a <see cref="LandLook"/>, on the Map, down its Cliffs and on the land beyond.
/// On the Map every facet lies exactly on the ground the simulation walks on. Only the light falls on it as if it were rough, so nothing on it floats, sinks or is hidden.
/// </summary>
public sealed class LandMesh
{
    /// <summary>How many facets there are along a cell of the Map.</summary>
    private const int Fine = 2;

    /// <summary>How long and wide a part of the ground is that is drawn or left out as one, in cells.</summary>
    private const int ChunkCells = 24;

    /// <summary>How far the finer part beyond the Map reaches, in cells.</summary>
    private const int NearBeyond = 24;

    /// <summary>How far up the steepest facet of level ground faces.</summary>
    private const float Steepest = 0.84f;

    /// <summary>How far up a facet beyond the Map faces at most when it shows the bare rock.</summary>
    private const float SteepSide = 0.62f;

    private const float WallEpsilon = 0.001f;

    private readonly MapTerrain _terrain;
    private readonly LandLook _look;
    private readonly LandShape _shape;
    private readonly int _seed;
    private readonly (Vector2 Middle, float Reach)[] _worn;
    private readonly List<(Vector2 Middle, float Radius)> _craters = [];
    private readonly LandGroup[] _groups;
    private readonly CliffLine _cliffs;
    private readonly int[] _firstFacet;
    private readonly Dictionary<Vector2I, ArrayMesh> _tops = [];
    private readonly HashSet<Vector2> _spent = [];

    public LandMesh(GeneratedMap map, LandLook look, LandShape shape)
    {
        (_terrain, _look, _shape, _seed) = (map.Terrain, look, shape, LandPlan.SeedOf(map));
        _worn =
        [
            .. Enumerable.Range(0, map.HqCount).Select(i => (MapSpots.Flat(map.GetHqPosition((Simulation.SideId)i)), look.WornReach)),
            // People come and go at both ends of a Ramp.
            .. map.Terrain.Ramps.SelectMany(ramp => new[] { ramp.BottomLanding(map.Terrain), ramp.TopLanding(map.Terrain) }.Select(end => (MapSpots.Flat(end), (ramp.Width * 0.5f) + 0.6f))),
        ];
        _groups = [.. LandGroups.Place(map, look).Where(group => group.Definition.Ground.Length > 0)];
        _cliffs = new CliffLine(_terrain, _seed);
        _firstFacet = new int[_terrain.CellsX * _terrain.CellsZ];
        PlaceCraters();
    }

    /// <summary>A piece of the land that is drawn as one.</summary>
    /// <param name="CastsShadow">False for level ground, which would only cost time in the shadows.</param>
    public readonly record struct Part(ArrayMesh Mesh, bool CastsShadow);

    /// <summary>All parts of the land that have anything to draw.</summary>
    public List<Part> Build()
    {
        List<(Action<Facets> Add, bool CastsShadow)> parts = [];
        Dictionary<int, Vector2I> tops = [];
        for (int z = 0; z < _terrain.CellsZ; z += ChunkCells)
        {
            for (int x = 0; x < _terrain.CellsX; x += ChunkCells)
            {
                (int fromX, int fromZ) = (x, z);
                tops[parts.Count] = new Vector2I(x / ChunkCells, z / ChunkCells);
                parts.Add((facets => AddMap(facets, fromX, fromZ), false));
                parts.Add((facets => AddCliffs(facets, fromX, fromZ), true));
            }
        }

        Vector2I near = new(NearMargin(_shape.Margin.X), NearMargin(_shape.Margin.Y));
        Rect2I fine = new(_shape.Margin - near, new Vector2I(_terrain.CellsX, _terrain.CellsZ) + (near * 2));
        for (int z = fine.Position.Y; z < fine.End.Y; z += ChunkCells)
        {
            for (int x = fine.Position.X; x < fine.End.X; x += ChunkCells)
            {
                (int fromX, int fromZ) = (x, z);
                parts.Add((facets => AddBeyond(facets, new Rect2I(fromX, fromZ, Math.Min(ChunkCells, fine.End.X - fromX), Math.Min(ChunkCells, fine.End.Y - fromZ)), 1, fine), true));
            }
        }

        const int farChunk = ChunkCells * 2;
        for (int z = 0; z < _shape.CellsZ; z += farChunk)
        {
            for (int x = 0; x < _shape.CellsX; x += farChunk)
            {
                (int fromX, int fromZ) = (x, z);
                parts.Add((facets => AddBeyond(facets, new Rect2I(fromX, fromZ, Math.Min(farChunk, _shape.CellsX - fromX), Math.Min(farChunk, _shape.CellsZ - fromZ)), LandShape.CoarseStep, fine), false));
            }
        }

        var built = new Facets[parts.Count];
        Parallel.For(0, parts.Count, i =>
        {
            built[i] = new Facets();
            parts[i].Add(built[i]);
        });
        List<Part> drawn = [];
        for (int i = 0; i < parts.Count; i++)
        {
            if (built[i].Count > 0)
            {
                drawn.Add(new Part(built[i].ToMesh(), parts[i].CastsShadow));
                if (tops.TryGetValue(i, out Vector2I chunk))
                {
                    _tops[chunk] = drawn[^1].Mesh;
                }
            }
        }

        return drawn;
    }

    /// <summary>Bares the earth round <paramref name="spot"/>, where a Deposit was used up, or lets the ground be as it was. Only the colours of a few facets change.</summary>
    public void SetSpent(Vector2 spot, bool isSpent)
    {
        if (!(isSpent ? _spent.Add(spot) : _spent.Remove(spot)))
        {
            return;
        }

        Vector2 low = spot - (Vector2.One * _look.SpentReach * 1.4f) - _terrain.Origin.ToGodot();
        Vector2 high = spot + (Vector2.One * _look.SpentReach * 1.4f) - _terrain.Origin.ToGodot();
        Surroundings near = Near(low + _terrain.Origin.ToGodot(), high + _terrain.Origin.ToGodot());
        for (int z = Math.Max(0, Mathf.FloorToInt(low.Y)); z < Math.Min(_terrain.CellsZ, high.Y); z++)
        {
            for (int x = Math.Max(0, Mathf.FloorToInt(low.X)); x < Math.Min(_terrain.CellsX, high.X); x++)
            {
                if (_terrain.IsInside(x, z) && _tops.TryGetValue(new Vector2I(x / ChunkCells, z / ChunkCells), out ArrayMesh? mesh))
                {
                    Facets again = new();
                    AddTops(again, x, z, near);
                    byte[] colours = again.ColourBytes();
                    mesh.SurfaceUpdateAttributeRegion(0, _firstFacet[_terrain.Index(x, z)] * (colours.Length / again.Count), colours);
                }
            }
        }
    }

    /// <summary>The finer part ends where the coarse steps do.</summary>
    private static int NearMargin(int margin)
    {
        int near = Math.Min(NearBeyond, margin);
        return near + ((margin - near) % LandShape.CoarseStep);
    }

    private void PlaceCraters()
    {
        MapRandom random = new(LandNoise.Salt(_seed, "craters"));
        Vector2 size = _terrain.Size.ToGodot() + (Vector2.One * 40f);
        int count = Mathf.RoundToInt(size.X * size.Y * _look.CratersPerThousand / 1000f);
        for (int i = 0; i < count; i++)
        {
            Vector2 middle = new((float)random.Range(-0.5, 0.5) * size.X, (float)random.Range(-0.5, 0.5) * size.Y);
            float luck = (float)random.NextDouble();
            _craters.Add((middle, Mathf.Lerp(_look.CraterRadius.X, _look.CraterRadius.Y, luck * luck)));
        }
    }

    // --- The Map ---

    private void AddMap(Facets facets, int fromX, int fromZ)
    {
        int toX = Math.Min(fromX + ChunkCells, _terrain.CellsX);
        int toZ = Math.Min(fromZ + ChunkCells, _terrain.CellsZ);
        Vector2 from = _shape.PlaceOf(fromX + _shape.Margin.X, fromZ + _shape.Margin.Y);
        Vector2 to = _shape.PlaceOf(toX + _shape.Margin.X, toZ + _shape.Margin.Y);
        Surroundings near = Near(from, to);
        for (int z = fromZ; z < toZ; z++)
        {
            for (int x = fromX; x < toX; x++)
            {
                if (!_terrain.IsInside(x, z))
                {
                    continue;
                }

                _firstFacet[_terrain.Index(x, z)] = facets.Count;
                AddTops(facets, x, z, near);
            }
        }
    }

    /// <summary>What there is near some ground that changes how it looks.</summary>
    private readonly record struct Surroundings(List<(Vector2 Middle, float Radius)> Craters, LandGroup[] Groups, Vector2[] Spent);

    private Surroundings Near(Vector2 from, Vector2 to) => new(
        CratersNear(from, to),
        [.. _groups.Where(group => new Rect2(from, to - from).Grow(group.Reach).HasPoint(group.Middle))],
        [.. _spent.Where(spot => new Rect2(from, to - from).Grow(_look.SpentReach * 1.4f).HasPoint(spot))]);

    private void AddTops(Facets facets, int x, int z, Surroundings near)
    {
        for (int half = 0; half < Fine * Fine; half++)
        {
            AddTop(facets, x, z, (x * Fine) + (half % Fine), (z * Fine) + (half / Fine), near);
        }
    }

    private void AddTop(Facets facets, int x, int z, int cornerX, int cornerZ, Surroundings near)
    {
        int cell = _terrain.Index(x, z);
        MapRamp? ramp = _terrain.RampAt(cell);
        Corner a = MapCorner(cell, cornerX, cornerZ, near.Craters);
        Corner b = MapCorner(cell, cornerX + 1, cornerZ, near.Craters);
        Corner c = MapCorner(cell, cornerX + 1, cornerZ + 1, near.Craters);
        Corner d = MapCorner(cell, cornerX, cornerZ + 1, near.Craters);
        if (((cornerX + cornerZ) & 1) == 0)
        {
            AddTopFacet(facets, a, b, c, ramp, near, (cornerX * 2, cornerZ));
            AddTopFacet(facets, a, c, d, ramp, near, ((cornerX * 2) + 1, cornerZ));
        }
        else
        {
            AddTopFacet(facets, a, b, d, ramp, near, (cornerX * 2, cornerZ));
            AddTopFacet(facets, b, c, d, ramp, near, ((cornerX * 2) + 1, cornerZ));
        }
    }

    private void AddTopFacet(Facets facets, Corner a, Corner b, Corner c, MapRamp? ramp, Surroundings near, (int X, int Z) number)
    {
        Vector3 middle = (a.At + b.At + c.At) / 3f;
        Vector2 place = new(middle.X, middle.Z);
        float mix = LandNoise.Hash(number.X, number.Z, _seed + 11);
        bool isWorn = ramp == null ? IsWorn(place, mix, near.Spent) : IsTrodden(ramp, place, mix);
        Color[] colours = isWorn ? _look.Worn : ramp == null ? GroundAt(near.Groups, place, mix) : _look.Ground;
        Color colour = Pick(colours, place, number, isWorn ? 1.7f : 1f);
        float bowl = 1f + ((a.Bowl + b.Bowl + c.Bowl) * 0.34f);
        colour = new Color(colour.R * bowl, colour.G * bowl, colour.B * bowl);
        facets.Add(a.At, b.At, c.At, Gentle(Facets.NormalOf(a.Seeming, b.Seeming, c.Seeming)), colour, 0f);
    }

    /// <summary><paramref name="normal"/>, but never so steep that a sliver of a facet turns black.</summary>
    private static Vector3 Gentle(Vector3 normal) => normal.Y >= Steepest ? normal : (normal + (Vector3.Up * (Steepest - normal.Y) * 2f)).Normalized();

    /// <summary>A corner of a facet: where it is, and where the light has it.</summary>
    /// <param name="Bowl">How far it is up the rim of a crater, or down in one when below 0, for its width.</param>
    private readonly record struct Corner(Vector3 At, float Lift, float Bowl = 0f)
    {
        public Vector3 Seeming => At + (Vector3.Up * Lift);
    }

    private Corner MapCorner(int cell, int cornerX, int cornerZ, List<(Vector2 Middle, float Radius)> craters)
    {
        Vector2 at = new(_terrain.Origin.X + (cornerX * (1f / Fine)), _terrain.Origin.Y + (cornerZ * (1f / Fine)));
        if (IsFree(cornerX, cornerZ))
        {
            at += new Vector2(LandNoise.Hash(cornerX, cornerZ, _seed + 1) - 0.5f, LandNoise.Hash(cornerX, cornerZ, _seed + 2) - 0.5f) * (0.58f / Fine);
        }

        at += _cliffs.AsideAt(cornerX, cornerZ);

        float lift = (LandNoise.Hills(at.X / 5.5f, at.Y / 5.5f, _seed + 3) * _look.Relief) + ((LandNoise.Hash(cornerX, cornerZ, _seed + 4) - 0.5f) * 2f * _look.Roughness);
        (float crater, float bowl) = CraterAt(at, craters);
        return new Corner(new Vector3(at.X, MapGround.HeightAt(_terrain, cell, at), at.Y), lift + crater, bowl);
    }

    /// <summary>True when a corner may be moved about: all round it is level ground of the Map, or one Ramp.</summary>
    private bool IsFree(int cornerX, int cornerZ)
    {
        int toX = cornerX / Fine;
        int toZ = cornerZ / Fine;
        int fromX = cornerX % Fine == 0 ? toX - 1 : toX;
        int fromZ = cornerZ % Fine == 0 ? toZ - 1 : toZ;
        (int Level, MapRamp? Ramp)? around = null;
        for (int z = fromZ; z <= toZ; z++)
        {
            for (int x = fromX; x <= toX; x++)
            {
                if (!_terrain.IsInside(x, z))
                {
                    return false;
                }

                int cell = _terrain.Index(x, z);
                MapRamp? ramp = _terrain.RampAt(cell);
                (int, MapRamp?) here = (ramp == null ? _terrain.LevelAt(cell) : 0, ramp);
                if (around is { } first && first != here)
                {
                    return false;
                }

                around = here;
            }
        }

        return true;
    }

    /// <summary>The colours of the ground of the group at <paramref name="place"/>, or else of open ground.</summary>
    private Color[] GroundAt(LandGroup[] groups, Vector2 place, float mix)
    {
        foreach (LandGroup group in groups)
        {
            if (group.Middle.DistanceTo(place) < group.Reach && mix > Mathf.SmoothStep(0.6f, 1f, group.DepthAt(place)))
            {
                return group.Definition.Ground;
            }
        }

        return _look.Ground;
    }

    /// <summary>True where a Ramp is bare: most of it, but for what grows in from its sides.</summary>
    private bool IsTrodden(MapRamp ramp, Vector2 place, float mix)
    {
        Vector2 from = place - new Vector2(_terrain.Origin.X, _terrain.Origin.Y) - new Vector2(ramp.MinX + (ramp.SizeX * 0.5f), ramp.MinZ + (ramp.SizeZ * 0.5f));
        float aside = Mathf.Abs(ramp.UphillStep.X != 0 ? from.Y : from.X) / (ramp.Width * 0.5f);
        return mix > Mathf.SmoothStep(0.55f, 1.05f, aside + (LandNoise.Hills(place.X / 1.6f, place.Y / 1.6f, _seed + 14) * 0.3f));
    }

    private bool IsWorn(Vector2 place, float mix, Vector2[] spent)
    {
        float ragged = LandNoise.Hills(place.X / 2.6f, place.Y / 2.6f, _seed + 12) * 1.9f;
        if (_worn.Any(worn => IsWornRound(worn.Middle, worn.Reach)) || spent.Any(spot => IsWornRound(spot, _look.SpentReach)))
        {
            return true;
        }

        // The higher the share, the lower the hills that count as bare.
        float bare = Mathf.Remap(LandNoise.Hills(place.X / 6.5f, place.Y / 6.5f, _seed + 13), 1f - (_look.BareShare * 2f), 1.12f - (_look.BareShare * 2f), 0f, 1f);
        return mix < bare;

        bool IsWornRound(Vector2 spot, float reach) =>
            mix > Mathf.SmoothStep(reach * 0.68f, reach, spot.DistanceTo(place) + (ragged * Mathf.Min(1f, reach / _look.WornReach)));
    }

    /// <summary>How high the craters seem to lift the ground at <paramref name="at"/>, in metres and for their own width.</summary>
    private static (float Lift, float Bowl) CraterAt(Vector2 at, List<(Vector2 Middle, float Radius)> craters)
    {
        (float lift, float bowl) = (0f, 0f);
        foreach ((Vector2 middle, float radius) in craters)
        {
            float q = middle.DistanceTo(at) / radius;
            if (q < 1.8f)
            {
                float rim = (q - 1f) * 3.2f;
                float here = (0.2f * Mathf.Exp(-rim * rim)) - (0.34f * (1f - Mathf.SmoothStep(0.25f, 1f, q)));
                lift += here * radius;
                bowl += here;
            }
        }

        return (lift, bowl);
    }

    private List<(Vector2 Middle, float Radius)> CratersNear(Vector2 from, Vector2 to) =>
        [.. _craters.Where(crater => crater.Middle.X > from.X - 6f && crater.Middle.X < to.X + 6f && crater.Middle.Y > from.Y - 6f && crater.Middle.Y < to.Y + 6f)];

    // --- Cliffs ---

    private void AddCliffs(Facets facets, int fromX, int fromZ)
    {
        for (int z = fromZ; z < Math.Min(fromZ + ChunkCells, _terrain.CellsZ); z++)
        {
            for (int x = fromX; x < Math.Min(fromX + ChunkCells, _terrain.CellsX); x++)
            {
                if (_terrain.IsInside(x, z))
                {
                    AddCliffsOf(facets, x, z);
                }
            }
        }
    }

    private void AddCliffsOf(Facets facets, int x, int z)
    {
        Vector2 low = new(_terrain.Origin.X + x, _terrain.Origin.Y + z);
        Vector2 high = low + Vector2.One;
        AddCliff(facets, x, z, x - 1, z, new Vector2(low.X, high.Y), low);
        AddCliff(facets, x, z, x + 1, z, new Vector2(high.X, low.Y), high);
        AddCliff(facets, x, z, x, z - 1, low, new Vector2(high.X, low.Y));
        AddCliff(facets, x, z, x, z + 1, high, new Vector2(low.X, high.Y));
    }

    private void AddCliff(Facets facets, int x, int z, int nextX, int nextZ, Vector2 a, Vector2 b)
    {
        int cell = _terrain.Index(x, z);
        (float topA, float topB) = (MapGround.HeightAt(_terrain, cell, a), MapGround.HeightAt(_terrain, cell, b));
        (float footA, float footB) = _terrain.IsInside(nextX, nextZ)
            ? (MapGround.HeightAt(_terrain, _terrain.Index(nextX, nextZ), a), MapGround.HeightAt(_terrain, _terrain.Index(nextX, nextZ), b))
            : (FootBeyond(a), FootBeyond(b));
        if (topA <= footA + WallEpsilon && topB <= footB + WallEpsilon)
        {
            return;
        }

        (footA, footB) = (Math.Min(footA, topA), Math.Min(footB, topB));
        Vector2 along = b - a;
        Vector3 outwards = new(along.Y, 0f, -along.X);
        Vector2I fine = new Vector2I(Mathf.RoundToInt(a.X - _terrain.Origin.X), Mathf.RoundToInt(a.Y - _terrain.Origin.Y)) * Fine;
        Vector2I step = new(Mathf.RoundToInt(along.X), Mathf.RoundToInt(along.Y));
        int rows = Math.Max(1, Mathf.CeilToInt(Math.Max(topA - footA, topB - footB) / 0.6f));
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < Fine; column++)
            {
                Corner lowLeft = WallCorner(column, row);
                Corner lowRight = WallCorner(column + 1, row);
                Corner highRight = WallCorner(column + 1, row + 1);
                Corner highLeft = WallCorner(column, row + 1);
                (int X, int Z) number = (Mathf.RoundToInt((a.X + b.X) * 40f) + column, Mathf.RoundToInt((a.Y + b.Y) * 40f) + (row * 7));
                float up = (row + 0.5f) / rows;
                AddWallFacet(lowLeft, lowRight, highRight, up, false, number);
                AddWallFacet(lowLeft, highRight, highLeft, up, row == rows - 1, (number.X, number.Z + 3));
            }
        }

        Corner WallCorner(int column, int row)
        {
            float t = column / (float)Fine;
            float up = row / (float)rows;
            Vector2I corner = fine + (step * column);
            // Its foot stands out, and between top and foot it is as rough as it likes.
            float outside = 1f - up + (row > 0 && row < rows ? (LandNoise.Hash(corner.X, corner.Y, _seed + 22 + row) - 0.5f) * 0.9f : 0f);
            Vector2 at = a.Lerp(b, t) + _cliffs.AsideAt(corner.X, corner.Y) + (_cliffs.OutwardsAt(corner.X, corner.Y) * outside);
            float y = Mathf.Lerp(Mathf.Lerp(footA, footB, t), Mathf.Lerp(topA, topB, t), up);
            return new Corner(new Vector3(at.X, y, at.Y), (LandNoise.Hash(corner.X, corner.Y + (row * 977), _seed + 21) - 0.5f) * 0.24f);
        }

        void AddWallFacet(Corner one, Corner two, Corner three, float up, bool isLip, (int X, int Z) number)
        {
            Vector3 normal = Facets.NormalOf(one.At + (outwards * one.Lift), two.At + (outwards * two.Lift), three.At + (outwards * three.Lift));
            Vector3 middle = (one.At + two.At + three.At) / 3f;
            Vector2 place = new(middle.X + middle.Y, middle.Z);
            // What grows on top hangs over here and there.
            bool isOvergrown = isLip && LandNoise.Hash(number.X, number.Z, _seed + 23) < 0.45f;
            Color colour = isOvergrown ? Pick(_look.Ground, new Vector2(middle.X, middle.Z), number, 1f) : Pick(_look.Cliffs, place, number, 0.6f);
            float shade = isOvergrown ? 1f : 0.86f + (up * 0.26f);
            facets.Add(one.At, two.At, three.At, normal, new Color(colour.R * shade, colour.G * shade, colour.B * shade), 0f);
        }
    }

    private float FootBeyond(Vector2 corner) =>
        _shape.HeightAt(Mathf.RoundToInt(corner.X - _terrain.Origin.X) + _shape.Margin.X, Mathf.RoundToInt(corner.Y - _terrain.Origin.Y) + _shape.Margin.Y);

    // --- Beyond the Map ---

    /// <summary>Adds the facets of <paramref name="part"/> that are outside the Map, and, when they are coarse, outside <paramref name="fine"/>.</summary>
    private void AddBeyond(Facets facets, Rect2I part, int step, Rect2I fine)
    {
        for (int z = part.Position.Y; z < part.End.Y; z += step)
        {
            for (int x = part.Position.X; x < part.End.X; x += step)
            {
                if (step > 1 ? fine.HasPoint(new Vector2I(x, z)) : _terrain.IsInside(x - _shape.Margin.X, z - _shape.Margin.Y))
                {
                    continue;
                }

                Vector3 a = BeyondCorner(x, z, step, fine);
                Vector3 b = BeyondCorner(x + step, z, step, fine);
                Vector3 c = BeyondCorner(x + step, z + step, step, fine);
                Vector3 d = BeyondCorner(x, z + step, step, fine);
                float distance = (_shape.DistanceAt(x, z) + _shape.DistanceAt(x + step, z + step)) * 0.5f;
                if (((x / step) + (z / step)) % 2 == 0)
                {
                    AddBeyondFacet(a, b, c, distance, (x * 2, z));
                    AddBeyondFacet(a, c, d, distance, ((x * 2) + 1, z));
                }
                else
                {
                    AddBeyondFacet(a, b, d, distance, (x * 2, z));
                    AddBeyondFacet(b, c, d, distance, ((x * 2) + 1, z));
                }
            }
        }

        void AddBeyondFacet(Vector3 a, Vector3 b, Vector3 c, float distance, (int X, int Z) number)
        {
            Vector3 middle = (a + b + c) / 3f;
            Vector2 place = new(middle.X, middle.Z);
            float mix = LandNoise.Hash(number.X, number.Z, _seed + 31);
            Color[] colours = distance < _look.RimWidth * (1f + (LandNoise.Hills(place.X / 3.5f, place.Y / 3.5f, _seed + 35) * 1.1f)) + (mix * 0.8f) - 0.4f ? _look.Rim : _look.Beyond;
            Vector3 normal = Facets.NormalOf(a, b, c);
            // Steep faces show the rock.
            colours = normal.Y < SteepSide && colours == _look.Beyond ? _look.Cliffs : colours;
            facets.Add(a, b, c, normal, Pick(colours, place, number, 1f), _shape.HazeAt(distance));
        }
    }

    private Vector3 BeyondCorner(int x, int z, int step, Rect2I fine)
    {
        bool onSeamX = (x == fine.Position.X || x == fine.End.X) && z >= fine.Position.Y && z <= fine.End.Y;
        bool onSeamZ = (z == fine.Position.Y || z == fine.End.Y) && x >= fine.Position.X && x <= fine.End.X;
        Vector2 at = _shape.PlaceOf(x, z);
        if (onSeamX || onSeamZ)
        {
            // The finer facets end on the straight sides of the coarse ones.
            const int coarse = LandShape.CoarseStep;
            int fromX = onSeamZ && !onSeamX ? x - Mathf.PosMod(x - fine.Position.X, coarse) : x;
            int fromZ = onSeamX ? z - Mathf.PosMod(z - fine.Position.Y, coarse) : z;
            float along = ((x - fromX) + (z - fromZ)) / (float)coarse;
            float height = along == 0f
                ? _shape.HeightAt(fromX, fromZ)
                : Mathf.Lerp(_shape.HeightAt(fromX, fromZ), _shape.HeightAt(fromX + (onSeamX ? 0 : coarse), fromZ + (onSeamX ? coarse : 0)), along);
            return new Vector3(at.X, height, at.Y);
        }

        float distance = _shape.DistanceAt(x, z);
        if (distance <= 0f)
        {
            return new Vector3(at.X, _shape.HeightAt(x, z), at.Y);
        }

        Vector2 aside = new Vector2(LandNoise.Hash(x, z, _seed + 32) - 0.5f, LandNoise.Hash(x, z, _seed + 33) - 0.5f) * (step * 0.6f);
        float rough = (LandNoise.Hash(x, z, _seed + 34) - 0.5f) * 2f * _look.Roughness * (step == 1 ? 1.6f : 4f);
        return new Vector3(at.X + aside.X, _shape.HeightAt(x, z) + rough, at.Y + aside.Y);
    }

    /// <summary>One of <paramref name="colours"/>, from dark to light, as the patches at <paramref name="place"/> have it.</summary>
    private Color Pick(Color[] colours, Vector2 place, (int X, int Z) number, float patches)
    {
        float hills = LandNoise.Hills(place.X * patches / _look.PatchSize, place.Y * patches / _look.PatchSize, _seed + 41);
        float at = 0.5f + (hills * 0.75f) + ((LandNoise.Hash(number.X, number.Z, _seed + 42) - 0.5f) * _look.Scatter);
        Color colour = colours[Math.Clamp((int)(at * colours.Length), 0, colours.Length - 1)];
        float shade = 1f + ((LandNoise.Hash(number.X, number.Z, _seed + 43) - 0.5f) * 2f * _look.FacetContrast);
        return new Color(colour.R * shade, colour.G * shade, colour.B * shade);
    }

    /// <summary>The facets of one part, each with a normal and a colour of its own.</summary>
    private sealed class Facets
    {
        private readonly List<Vector3> _corners = [];
        private readonly List<Vector3> _normals = [];
        private readonly List<Color> _colours = [];

        public int Count => _corners.Count / 3;

        public static Vector3 NormalOf(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 normal = (c - a).Cross(b - a);
            return normal.LengthSquared() > 1e-12f ? normal.Normalized() : Vector3.Up;
        }

        public void Add(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Color colour, float haze)
        {
            colour.A = 1f - haze;
            foreach (Vector3 corner in (ReadOnlySpan<Vector3>)[a, b, c])
            {
                _corners.Add(corner);
                _normals.Add(normal);
                _colours.Add(colour);
            }
        }

        /// <summary>The colours as the mesh of <see cref="ToMesh"/> stores them.</summary>
        public byte[] ColourBytes() => [.. _colours.SelectMany(colour => new[] { colour.R, colour.G, colour.B, colour.A }).Select(part => (byte)Math.Clamp((int)(part * 255f), 0, 255))];

        public ArrayMesh ToMesh()
        {
            Godot.Collections.Array arrays = [];
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _corners.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = _colours.ToArray();
            ArrayMesh mesh = new();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }
    }
}
