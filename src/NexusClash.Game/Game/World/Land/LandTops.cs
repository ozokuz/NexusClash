using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Environments;

namespace NexusClash.World.Land;

/// <summary>The facets on top of the Map, with its craters, what people have worn bare and the ground of its groups.</summary>
internal sealed class LandTops
{
    /// <summary>How far up the steepest facet of level ground faces.</summary>
    private const float Steepest = 0.84f;

    private readonly MapTerrain _terrain;
    private readonly LandLook _look;
    private readonly CliffLine _cliffs;
    private readonly LandPalette _palette;
    private readonly int _seed;
    private readonly (Vector2 Middle, float Reach)[] _worn;
    private readonly List<Crater> _craters = [];
    private readonly LandGroup[] _groups;
    private readonly int[] _firstFacet;
    private readonly HashSet<Vector2> _spent = [];

    /// <summary>How far from a used up Deposit a facet may still change: the bare earth fades unevenly.</summary>
    private readonly float _spentMargin;

    public LandTops(GeneratedMap map, LandLook look, CliffLine cliffs, LandPalette palette, int seed)
    {
        (_terrain, _look, _cliffs, _palette, _seed) = (map.Terrain, look, cliffs, palette, seed);
        _spentMargin = look.SpentReach * 1.6f;
        _worn =
        [
            .. Enumerable.Range(0, map.HqCount).Select(i => (MapSpots.Flat(map.GetHqPosition((SideId)i)), look.WornReach)),
            // People come and go at both ends of a Ramp.
            .. map.Terrain.Ramps.SelectMany(ramp => new[] { ramp.BottomLanding(map.Terrain), ramp.TopLanding(map.Terrain) }.Select(end => (MapSpots.Flat(end), (ramp.Width * 0.5f) + 0.6f))),
        ];
        _groups = [.. LandGroups.Place(map, look).Where(group => group.Definition.Ground.Length > 0)];
        _firstFacet = new int[_terrain.CellsX * _terrain.CellsZ];
        PlaceCraters();
    }

    /// <summary>Adds the facets of the cells in <paramref name="part"/>, which are all in <paramref name="facets"/> and nothing else is.</summary>
    public void AddTo(Facets facets, Rect2I part)
    {
        Vector2 origin = _terrain.Origin.ToGodot();
        Surroundings near = Near(origin + part.Position, origin + part.End);
        for (int z = part.Position.Y; z < part.End.Y; z++)
        {
            for (int x = part.Position.X; x < part.End.X; x++)
            {
                if (_terrain.IsInside(x, z))
                {
                    _firstFacet[_terrain.Index(x, z)] = facets.Count;
                    AddCell(facets, x, z, near);
                }
            }
        }
    }

    /// <summary>Bares the earth round <paramref name="spot"/>, or lets the ground be as it was; false when it already is.</summary>
    public bool SetSpent(Vector2 spot, bool isSpent) => isSpent ? _spent.Add(spot) : _spent.Remove(spot);

    /// <summary>The cells round <paramref name="spot"/> that lie beyond the edge of the Map, by their numbers on it, and that <see cref="SetSpent"/> may change.</summary>
    public IEnumerable<Vector2I> BeyondRound(Vector2 spot)
    {
        Vector2 middle = spot - _terrain.Origin.ToGodot();
        for (int z = Mathf.FloorToInt(middle.Y - _spentMargin); z < middle.Y + _spentMargin; z++)
        {
            for (int x = Mathf.FloorToInt(middle.X - _spentMargin); x < middle.X + _spentMargin; x++)
            {
                if (!_terrain.IsInside(x, z))
                {
                    yield return new Vector2I(x, z);
                }
            }
        }
    }

    /// <summary>The cells round <paramref name="spot"/> that <see cref="SetSpent"/> may change: their facets anew, and how many come before them in what <see cref="AddTo"/> added them to.</summary>
    public IEnumerable<(Vector2I Cell, int First, Facets Again)> Redraw(Vector2 spot)
    {
        Vector2 low = spot - (Vector2.One * _spentMargin);
        Vector2 high = spot + (Vector2.One * _spentMargin);
        Surroundings near = Near(low, high);
        (low, high) = (low - _terrain.Origin.ToGodot(), high - _terrain.Origin.ToGodot());
        for (int z = Math.Max(0, Mathf.FloorToInt(low.Y)); z < Math.Min(_terrain.CellsZ, high.Y); z++)
        {
            for (int x = Math.Max(0, Mathf.FloorToInt(low.X)); x < Math.Min(_terrain.CellsX, high.X); x++)
            {
                if (_terrain.IsInside(x, z))
                {
                    Facets again = new();
                    AddCell(again, x, z, near);
                    yield return (new Vector2I(x, z), _firstFacet[_terrain.Index(x, z)], again);
                }
            }
        }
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
            _craters.Add(new Crater(middle, Mathf.Lerp(_look.CraterRadius.X, _look.CraterRadius.Y, luck * luck)));
        }
    }

    public readonly record struct Crater(Vector2 Middle, float Radius);

    /// <summary>What there is near some ground that changes how it looks.</summary>
    public readonly record struct Surroundings(List<Crater> Craters, LandGroup[] Groups, Vector2[] Spent);

    public Surroundings Near(Vector2 from, Vector2 to) => new(
        CratersNear(from, to),
        [.. _groups.Where(group => new Rect2(from, to - from).Grow(group.Reach * 1.3f).HasPoint(group.Middle))],
        [.. _spent.Where(spot => new Rect2(from, to - from).Grow(_spentMargin).HasPoint(spot))]);

    private void AddCell(Facets facets, int x, int z, Surroundings near)
    {
        for (int half = 0; half < LandMesh.Fine * LandMesh.Fine; half++)
        {
            AddTop(facets, x, z, (x * LandMesh.Fine) + (half % LandMesh.Fine), (z * LandMesh.Fine) + (half / LandMesh.Fine), near);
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
        Color colour = ColourAt(place, ramp, near, number);
        float bowl = 1f + ((a.Bowl + b.Bowl + c.Bowl) * 0.34f);
        facets.Add(a.At, b.At, c.At, Gentle(Facets.NormalOf(a.Seeming, b.Seeming, c.Seeming)), colour.Shaded(bowl), 0f);
    }

    /// <summary>The colour of a facet of the ground, also beyond the edge of the Map.</summary>
    /// <param name="number">Which facet it is.</param>
    public Color ColourAt(Vector2 place, MapRamp? ramp, Surroundings near, (int X, int Z) number)
    {
        Color colour = _palette.Pick(_look.Ground, place, number, 1f);
        if (ramp == null)
        {
            // The ground of those listed first lies on top.
            for (int i = near.Groups.Length - 1; i >= 0; i--)
            {
                float grown = _palette.ToneOf(1f - Mathf.SmoothStep(0.45f, 1.1f, near.Groups[i].DepthAt(place)), number);
                colour = grown > 0f ? colour.Lerp(_palette.Pick(near.Groups[i].Definition.Ground, place, number, 1f), grown) : colour;
            }
        }

        float worn = _palette.ToneOf(ramp == null ? WornAt(place, near.Spent) : TroddenAt(ramp, place), number);
        return worn > 0f ? colour.Lerp(_palette.Pick(_look.Worn, place, number, 1.7f), worn) : colour;
    }

    /// <summary>The colour of a facet of bare rock.</summary>
    public Color RockAt(Vector2 place, (int X, int Z) number) => _palette.Pick(_look.Cliffs, place, number, 1f);

    /// <summary><paramref name="normal"/>, but never so steep that a sliver of a facet turns black.</summary>
    private static Vector3 Gentle(Vector3 normal) => normal.Y >= Steepest ? normal : (normal + (Vector3.Up * (Steepest - normal.Y) * 2f)).Normalized();

    /// <summary>A corner of a facet: where it is, and where the light has it.</summary>
    /// <param name="Bowl">How far it is up the rim of a crater, or down in one when below 0, for its width.</param>
    private readonly record struct Corner(Vector3 At, float Lift, float Bowl = 0f)
    {
        public Vector3 Seeming => At + (Vector3.Up * Lift);
    }

    private Corner MapCorner(int cell, int cornerX, int cornerZ, List<Crater> craters)
    {
        Vector2 at = new(_terrain.Origin.X + (cornerX * (1f / LandMesh.Fine)), _terrain.Origin.Y + (cornerZ * (1f / LandMesh.Fine)));
        if (IsFree(cornerX, cornerZ))
        {
            at += new Vector2(LandNoise.Hash(cornerX, cornerZ, _seed + 1) - 0.5f, LandNoise.Hash(cornerX, cornerZ, _seed + 2) - 0.5f) * (0.58f / LandMesh.Fine);
        }

        at += _cliffs.AsideAt(cornerX, cornerZ);

        float lift = (LandNoise.Hills(at.X / 5.5f, at.Y / 5.5f, _seed + 3) * _look.Relief) + ((LandNoise.Hash(cornerX, cornerZ, _seed + 4) - 0.5f) * 2f * _look.Roughness);
        (float crater, float bowl) = CraterAt(at, craters);
        return new Corner(new Vector3(at.X, MapGround.HeightAt(_terrain, cell, at), at.Y), lift + crater, bowl);
    }

    /// <summary>True when a corner may be moved about: all round it is level ground of the Map, or one Ramp.</summary>
    private bool IsFree(int cornerX, int cornerZ)
    {
        int toX = cornerX / LandMesh.Fine;
        int toZ = cornerZ / LandMesh.Fine;
        int fromX = cornerX % LandMesh.Fine == 0 ? toX - 1 : toX;
        int fromZ = cornerZ % LandMesh.Fine == 0 ? toZ - 1 : toZ;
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

    /// <summary>How bare a Ramp is at <paramref name="place"/>: most of it, but for what grows in from its sides.</summary>
    private float TroddenAt(MapRamp ramp, Vector2 place)
    {
        Vector2 from = place - new Vector2(_terrain.Origin.X, _terrain.Origin.Y) - new Vector2(ramp.MinX + (ramp.SizeX * 0.5f), ramp.MinZ + (ramp.SizeZ * 0.5f));
        float aside = Mathf.Abs(ramp.UphillStep.X != 0 ? from.Y : from.X) / (ramp.Width * 0.5f);
        return 1f - Mathf.SmoothStep(0.45f, 1.15f, aside + (LandNoise.Hills(place.X / 1.6f, place.Y / 1.6f, _seed + 14) * 0.3f));
    }

    /// <summary>How bare the earth is at <paramref name="place"/>, from 0 to 1, fading over some facets.</summary>
    private float WornAt(Vector2 place, Vector2[] spent)
    {
        float worn = 0f;
        if (_look.BareShare > 0f)
        {
            // The higher the share, the lower the hills that count as bare.
            float middle = 1.06f - (_look.BareShare * 2f);
            worn = Mathf.Clamp(Mathf.Remap(LandNoise.Hills(place.X / 6.5f, place.Y / 6.5f, _seed + 13), middle - 0.3f, middle + 0.3f, 0f, 1f), 0f, 1f);
        }

        float ragged = LandNoise.Hills(place.X / 2.6f, place.Y / 2.6f, _seed + 12) * 1.9f;
        foreach ((Vector2 middle, float reach) in _worn)
        {
            worn = Mathf.Max(worn, WornRound(middle, reach));
        }

        foreach (Vector2 spot in spent)
        {
            worn = Mathf.Max(worn, WornRound(spot, _look.SpentReach));
        }

        return worn;

        float WornRound(Vector2 spot, float reach) =>
            1f - Mathf.SmoothStep(reach * 0.6f, reach * 1.08f, spot.DistanceTo(place) + (ragged * Mathf.Min(1f, reach / _look.WornReach)));
    }

    /// <summary>How high the craters seem to lift the ground at <paramref name="at"/>, in metres and for their own width.</summary>
    public static (float Lift, float Bowl) CraterAt(Vector2 at, List<Crater> craters)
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

    private List<Crater> CratersNear(Vector2 from, Vector2 to) =>
        [.. _craters.Where(crater => crater.Middle.X > from.X - 6f && crater.Middle.X < to.X + 6f && crater.Middle.Y > from.Y - 6f && crater.Middle.Y < to.Y + 6f)];
}
