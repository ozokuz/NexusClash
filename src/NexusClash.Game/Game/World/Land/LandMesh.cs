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
    private readonly Vector2[] _worn;
    private readonly List<(Vector2 Middle, float Radius)> _craters = [];

    public LandMesh(GeneratedMap map, LandLook look, LandShape shape)
    {
        (_terrain, _look, _shape, _seed) = (map.Terrain, look, shape, LandPlan.SeedOf(map));
        _worn = [.. Enumerable.Range(0, map.HqCount).Select(i => map.GetHqPosition((Simulation.SideId)i)).Select(hq => new Vector2(hq.X, hq.Z))];
        PlaceCraters();
    }

    /// <summary>A piece of the land that is drawn as one.</summary>
    /// <param name="CastsShadow">False for level ground, which would only cost time in the shadows.</param>
    public readonly record struct Part(ArrayMesh Mesh, bool CastsShadow);

    /// <summary>All parts of the land that have anything to draw.</summary>
    public List<Part> Build()
    {
        List<(Action<Facets> Add, bool CastsShadow)> parts = [];
        for (int z = 0; z < _terrain.CellsZ; z += ChunkCells)
        {
            for (int x = 0; x < _terrain.CellsX; x += ChunkCells)
            {
                (int fromX, int fromZ) = (x, z);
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

        Facets[] built = new Facets[parts.Count];
        Parallel.For(0, parts.Count, i =>
        {
            built[i] = new Facets();
            parts[i].Add(built[i]);
        });
        return [.. built.Zip(parts).Where(both => both.First.Count > 0).Select(both => new Part(both.First.ToMesh(), both.Second.CastsShadow))];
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
        List<(Vector2 Middle, float Radius)> craters = CratersNear(_shape.PlaceOf(fromX + _shape.Margin.X, fromZ + _shape.Margin.Y), _shape.PlaceOf(toX + _shape.Margin.X, toZ + _shape.Margin.Y));
        for (int z = fromZ; z < toZ; z++)
        {
            for (int x = fromX; x < toX; x++)
            {
                if (!_terrain.IsInside(x, z))
                {
                    continue;
                }

                for (int half = 0; half < Fine * Fine; half++)
                {
                    AddTop(facets, x, z, (x * Fine) + (half % Fine), (z * Fine) + (half / Fine), craters);
                }
            }
        }
    }

    private void AddTop(Facets facets, int x, int z, int cornerX, int cornerZ, List<(Vector2 Middle, float Radius)> craters)
    {
        int cell = _terrain.Index(x, z);
        bool isRamp = _terrain.IsRamp(cell);
        Corner a = MapCorner(cell, cornerX, cornerZ, craters);
        Corner b = MapCorner(cell, cornerX + 1, cornerZ, craters);
        Corner c = MapCorner(cell, cornerX + 1, cornerZ + 1, craters);
        Corner d = MapCorner(cell, cornerX, cornerZ + 1, craters);
        if (((cornerX + cornerZ) & 1) == 0)
        {
            AddTopFacet(facets, a, b, c, isRamp, (cornerX * 2, cornerZ));
            AddTopFacet(facets, a, c, d, isRamp, ((cornerX * 2) + 1, cornerZ));
        }
        else
        {
            AddTopFacet(facets, a, b, d, isRamp, (cornerX * 2, cornerZ));
            AddTopFacet(facets, b, c, d, isRamp, ((cornerX * 2) + 1, cornerZ));
        }
    }

    private void AddTopFacet(Facets facets, Corner a, Corner b, Corner c, bool isRamp, (int X, int Z) number)
    {
        Vector3 middle = (a.At + b.At + c.At) / 3f;
        Vector2 place = new(middle.X, middle.Z);
        float mix = LandNoise.Hash(number.X, number.Z, _seed + 11);
        Color colour = isRamp || IsWorn(place, mix) ? Pick(_look.Worn, place, number, 1.7f) : Pick(_look.Ground, place, number, 1f);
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

        float lift = (LandNoise.Hills(at.X / 5.5f, at.Y / 5.5f, _seed + 3) * _look.Relief) + ((LandNoise.Hash(cornerX, cornerZ, _seed + 4) - 0.5f) * 2f * _look.Roughness);
        (float crater, float bowl) = CraterAt(at, craters);
        return new Corner(new Vector3(at.X, MapGround.HeightAt(_terrain, cell, at), at.Y), lift + crater, bowl);
    }

    /// <summary>True when a corner may be moved about: all round it is level ground of the Map.</summary>
    private bool IsFree(int cornerX, int cornerZ)
    {
        int toX = cornerX / Fine;
        int toZ = cornerZ / Fine;
        int fromX = cornerX % Fine == 0 ? toX - 1 : toX;
        int fromZ = cornerZ % Fine == 0 ? toZ - 1 : toZ;
        int? level = null;
        for (int z = fromZ; z <= toZ; z++)
        {
            for (int x = fromX; x <= toX; x++)
            {
                if (!_terrain.IsInside(x, z) || _terrain.IsRamp(_terrain.Index(x, z)) || (level is int first && first != _terrain.LevelAt(_terrain.Index(x, z))))
                {
                    return false;
                }

                level = _terrain.LevelAt(_terrain.Index(x, z));
            }
        }

        return true;
    }

    private bool IsWorn(Vector2 place, float mix)
    {
        float ragged = LandNoise.Hills(place.X / 2.6f, place.Y / 2.6f, _seed + 12) * 1.9f;
        foreach (Vector2 spot in _worn)
        {
            float distance = spot.DistanceTo(place) + ragged;
            if (mix > Mathf.SmoothStep(_look.WornReach * 0.68f, _look.WornReach, distance))
            {
                return true;
            }
        }

        // The higher the share, the lower the hills that count as bare.
        float bare = Mathf.Remap(LandNoise.Hills(place.X / 6.5f, place.Y / 6.5f, _seed + 13), 1f - (_look.BareShare * 2f), 1.12f - (_look.BareShare * 2f), 0f, 1f);
        return mix < bare;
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
        int rows = Math.Max(1, Mathf.CeilToInt(Math.Max(topA - footA, topB - footB) / 0.7f));
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < Fine; column++)
            {
                Corner lowLeft = WallCorner(column, row);
                Corner lowRight = WallCorner(column + 1, row);
                Corner highRight = WallCorner(column + 1, row + 1);
                Corner highLeft = WallCorner(column, row + 1);
                (int X, int Z) number = (Mathf.RoundToInt((a.X + b.X) * 40f) + column, Mathf.RoundToInt((a.Y + b.Y) * 40f) + (row * 7));
                AddWallFacet(lowLeft, lowRight, highRight, number);
                AddWallFacet(lowLeft, highRight, highLeft, (number.X, number.Z + 3));
            }
        }

        Corner WallCorner(int column, int row)
        {
            float t = column / (float)Fine;
            float up = row / (float)rows;
            Vector2 at = a.Lerp(b, t);
            float y = Mathf.Lerp(Mathf.Lerp(footA, footB, t), Mathf.Lerp(topA, topB, t), up);
            int numberX = Mathf.RoundToInt(at.X * 4f);
            int numberZ = Mathf.RoundToInt(at.Y * 4f) + (Mathf.RoundToInt(y * 4f) * 977);
            return new Corner(new Vector3(at.X, y, at.Y), (LandNoise.Hash(numberX, numberZ, _seed + 21) - 0.5f) * 0.4f);
        }

        void AddWallFacet(Corner one, Corner two, Corner three, (int X, int Z) number)
        {
            Vector3 normal = Facets.NormalOf(one.At + (outwards * one.Lift), two.At + (outwards * two.Lift), three.At + (outwards * three.Lift));
            Vector3 middle = (one.At + two.At + three.At) / 3f;
            facets.Add(one.At, two.At, three.At, normal, Pick(_look.Cliffs, new Vector2(middle.X + middle.Y, middle.Z), number, 0.6f), 0f);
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
