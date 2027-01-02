using System;
using System.Collections.Generic;
using Godot;
using NexusClash.World.Border;
using NexusClash.World.Land;

namespace NexusClash.World.Masses;

/// <summary>Builds the mesh of some columns of a mass: a bevelled, slightly tilted top, the sides that show, and lumps of ore in some of them.</summary>
internal sealed partial class MassMesh
{
    /// <summary>How far below the top of a lower neighbour a side goes on, as that top is tilted.</summary>
    private const float Overlap = 0.4f;

    /// <summary>How far into the ground a side goes.</summary>
    private const float Footing = 0.6f;

    /// <summary>How far beyond the edge of the Map the seams end, in metres.</summary>
    private const float SeamsEnd = 4f;

    private const float Bevel = 0.16f;
    private const float BevelHeight = 0.08f;
    private const float Tilt = 0.3f;

    /// <summary>How far under its top a column throws its shadow from, so that none falls on the top itself, and from what drop on a side does too.</summary>
    private const float ShadeDepth = 0.06f;
    private const float ShadeDrop = 0.3f;

    private readonly MassColumns _columns;
    private readonly MassLook _look;
    private readonly Func<int, int, bool> _isStanding;
    private readonly List<Vector3> _corners = [];
    private readonly List<Vector3> _normals = [];
    private readonly List<Color> _colours = [];
    private readonly List<Vector2> _looks = [];
    private readonly List<Vector3> _shade = [];
    private readonly Vector3[] _rim = new Vector3[6];

    /// <summary>How much of its colour the column that is being added has (<see cref="BeyondMap"/>).</summary>
    private float _left = 1f;

    /// <param name="isStanding">True for a column that is drawn now.</param>
    public MassMesh(MassColumns columns, MassLook look, Func<int, int, bool> isStanding)
    {
        _columns = columns;
        _look = look;
        _isStanding = isStanding;
    }

    public int Facets => _corners.Count / 3;

    /// <summary>What stands beside a column.</summary>
    internal enum Neighbour
    {
        Standing,

        /// <summary>Open ground, or rock that the viewer hasn't found.</summary>
        None,

        /// <summary>The place of a piece that somebody took out.</summary>
        Broken,
    }

    /// <summary>Adds the column of a cell.</summary>
    /// <param name="beside">What stands on each of its six sides.</param>
    /// <param name="lift">How far to draw it outside itself, for what lies over it.</param>
    /// <param name="withOre">False to leave the lumps out.</param>
    public void Add(int x, int z, ReadOnlySpan<Neighbour> beside, float lift = 0f, bool withOre = true)
    {
        if (_columns.Drift is DriftField drift)
        {
            AddDrift(drift, x, z, beside, lift);
            return;
        }

        if (_columns.Heap is HeapField heap)
        {
            AddHeap(heap, x, z, beside, lift);
            return;
        }

        Vector2 at = _columns.MiddleOf(x, z);
        float top = _columns.TopOf(x, z) + lift;
        float ground = _columns.GroundAt(_columns.CellOf(x, z));
        float vein = LandNoise.Smooth(at.X * 0.16f, at.Y * 0.16f, 41);
        float distance = _columns.DistanceOf(x, z);
        _left = 1f - BeyondFade(x, z);
        // Nobody gets at the ore beyond the edge, so little of it shows there.
        float seam = _look.Ore.A <= 0f ? 0f : Mathf.Clamp((vein - 0.02f) * 2.6f, 0f, 1f) * Mathf.Max(0f, 1f - (distance / SeamsEnd));
        bool hasLumps = withOre && _look.Ore.A > 0f && distance <= 0f && vein > 0.05f && LandNoise.Hash(x, z, 9) < 0.08f;
        float tone = (LandNoise.Hash(x, z, 5) - 0.5f) * 0.12f;
        Vector2 tilt = new((LandNoise.Hash(x, z, 6) - 0.5f) * Tilt, (LandNoise.Hash(x, z, 7) - 0.5f) * Tilt);
        for (int i = 0; i < 6; i++)
        {
            // The corner before side i, so that side i goes from this one to the next.
            Vector2 corner = _columns.CornerOf(x, z, (i + 5) % 6);
            Vector2 out2 = corner - at;
            corner += out2 * lift;
            _rim[i] = new Vector3(corner.X, top + out2.Dot(tilt), corner.Y);
        }

        for (int i = 1; i < 5; i++)
        {
            AddShade(_rim[0], _rim[i], _rim[i + 1]);
        }

        Vector3 middle = new(at.X, top + 0.06f, at.Y);
        Vector3 crown = middle + (Vector3.Up * BevelHeight);
        Color colour = Shade(_look.Top, tone);
        Color edge = Shade(colour, 0.08f);
        for (int i = 0; i < 6; i++)
        {
            Vector3 a = _rim[i];
            Vector3 b = _rim[(i + 1) % 6];
            Vector3 innerA = a.Lerp(middle, Bevel) + (Vector3.Up * BevelHeight);
            Vector3 innerB = b.Lerp(middle, Bevel) + (Vector3.Up * BevelHeight);
            Facet(a, b, innerB, edge, default);
            Facet(a, innerB, innerA, edge, default);
            Facet(innerA, innerB, crown, colour, default);

            (int nextX, int nextZ) = MassColumns.Beside(x, z, i);
            bool isInner = beside[i] == Neighbour.Standing;
            float next = isInner ? _columns.TopOf(nextX, nextZ) : ground;
            float foot = isInner ? next - Overlap : Mathf.Min(ground, _columns.GroundAt(_columns.CellOf(nextX, nextZ))) - Footing;
            if (foot >= top)
            {
                continue;
            }

            Color side = Shade(beside[i] == Neighbour.Broken ? _look.Fresh : _look.Side, tone + ((LandNoise.Hash(x + i, z, 8) - 0.5f) * 0.06f));
            Vector3 footA = a with { Y = foot };
            Vector3 footB = b with { Y = foot };
            if (!isInner || next < top - ShadeDrop)
            {
                AddShade(a, footB, b);
                AddShade(a, footA, footB);
            }

            Facet(a, footB, b, side, new Vector2(seam, 0f));
            Facet(a, footA, footB, side, new Vector2(seam, 0f));
            if (hasLumps && next < top - 0.5f)
            {
                Vector2 outwards = (((new Vector2(a.X, a.Z) + new Vector2(b.X, b.Z)) * 0.5f) - at).Normalized();
                float low = Mathf.Max(ground + 0.3f, next);
                for (int lump = 0; lump < 2; lump++)
                {
                    float height = Mathf.Lerp(low, top, 0.4f + (0.5f * lump * LandNoise.Hash(x, z, 20 + i)));
                    AddLump(((a + b) * 0.5f) with { Y = height }, new Vector3(outwards.X, 0f, outwards.Y), 0.22f + (LandNoise.Hash(x + lump, z, 11 + i) * 0.2f), (x * 977) + (z * 13) + i + lump);
                }
            }
        }

        if (hasLumps && LandNoise.Hash(x, z, 12) < 0.4f)
        {
            AddLump(crown, Vector3.Up, 0.32f, (x * 31) + z);
        }
    }

    /// <summary>The mesh of all that was added, or null for nothing; this is empty again then.</summary>
    public ArrayMesh? Take()
    {
        if (_corners.Count == 0)
        {
            return null;
        }

        using Godot.Collections.Array arrays = [];
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _corners.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _colours.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = _looks.ToArray();
        ArrayMesh mesh = new();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        _corners.Clear();
        _normals.Clear();
        _colours.Clear();
        _looks.Clear();
        return mesh;
    }

    /// <summary>What throws the shadow of all that was added: the same columns without bevels, lumps and the sides between columns of about one height, a fifth of the facets.</summary>
    public ArrayMesh? TakeShade()
    {
        if (_shade.Count == 0)
        {
            return null;
        }

        using Godot.Collections.Array arrays = [];
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _shade.ToArray();
        ArrayMesh mesh = new();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        _shade.Clear();
        return mesh;
    }

    private float BeyondFade(int x, int z) => BeyondMap.FadeAt(_columns.DistanceOf(x, z));

    private void AddShade(Vector3 a, Vector3 b, Vector3 c)
    {
        _shade.Add(a + (Vector3.Down * ShadeDepth));
        _shade.Add(b + (Vector3.Down * ShadeDepth));
        _shade.Add(c + (Vector3.Down * ShadeDepth));
    }

    /// <summary>A lump of ore sunk into the rock at <paramref name="at"/>, looking along <paramref name="outwards"/>.</summary>
    private void AddLump(Vector3 at, Vector3 outwards, float size, int seed)
    {
        Vector3 aside = outwards.Cross(Mathf.Abs(outwards.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized();
        Vector3 up = outwards.Cross(aside);
        Span<Vector3> ring = stackalloc Vector3[6];
        Span<Vector3> inner = stackalloc Vector3[6];
        for (int i = 0; i < 6; i++)
        {
            (float sin, float cos) = Mathf.SinCos((i + (LandNoise.Hash(seed, i, 1) * 0.5f)) * Mathf.Tau / 6f);
            Vector3 way = ((aside * cos) + (up * sin)) * size * (0.8f + (LandNoise.Hash(seed, i, 2) * 0.4f));
            ring[i] = at + way - (outwards * size * 0.35f);
            inner[i] = at + (way * 0.55f) + (outwards * size * (0.3f + (LandNoise.Hash(seed, i, 3) * 0.2f)));
        }

        Vector3 tip = at + (outwards * size * 0.6f);
        for (int i = 0; i < 6; i++)
        {
            int j = (i + 1) % 6;
            Color colour = _look.Ore.Lightened(LandNoise.Hash(seed, i, 4) * 0.15f);
            Facet(ring[i], inner[j], ring[j], colour, new Vector2(0f, 1f));
            Facet(ring[i], inner[i], inner[j], colour, new Vector2(0f, 1f));
            Facet(inner[i], tip, inner[j], colour, new Vector2(0f, 1f));
        }
    }

    private void Facet(Vector3 a, Vector3 b, Vector3 c, Color colour, Vector2 look)
    {
        Vector3 normal = Land.Facets.NormalOf(a, b, c);
        for (int i = 0; i < 3; i++)
        {
            _corners.Add(i == 0 ? a : i == 1 ? b : c);
            _normals.Add(normal);
            _colours.Add(colour with { A = _left });
            _looks.Add(look);
        }
    }

    private static Color Shade(Color colour, float by) => new(colour.R + by, colour.G + by, colour.B + by);
}
