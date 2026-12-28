using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Fog;

/// <summary>
/// How far one sees into woods and rock fields: a line of sight ends once it has crossed <see cref="FillRecord.SightDepth"/> metres of ground under the
/// pieces of a fill that <see cref="FillRecord.BlocksSight"/>. Pieces on a lower Elevation level than the eyes don't count. It goes by the cells of the fog grid, so the
/// fog as it is drawn and every other question about sight go by the same lines.
///
/// What is hidden from a cell is worked out once and kept until a piece that is seen from there falls or comes back. A piece nobody sees from there is behind what hides
/// it, so it makes no difference. For the same reason a LAN Guest, who knows only what its Team saw, comes to the same result: every piece that hides something is itself seen.
/// </summary>
internal sealed class FillSight
{
    /// <summary>What rounding may take from the metres crossed.</summary>
    private const float Slack = 0.001f;

    /// <summary>Views reach in steps of this many cells, so that ranges which hardly differ share their answers.</summary>
    private const int ReachStep = 4;

    /// <summary>How far, in cells, the cell of something in range may be from that of the eyes beyond the range itself.</summary>
    private const float CellMargin = 1.5f;

    private const int TileCells = 8;

    private readonly Vector2 _origin;
    private readonly int _width;
    private readonly int _height;
    private readonly int _tilesX;
    private readonly ValueList<FillRecord> _fills;
    private readonly int _widest;

    /// <summary>The level of each cell; null on flat ground.</summary>
    private readonly byte[]? _levels;

    /// <summary>The number of the fill whose piece stands with its middle on a cell, counted from 1; 0 for none.</summary>
    private readonly byte[] _middles;

    /// <summary>The share of what sight can cross that a metre of each cell takes; 0 for open ground.</summary>
    private readonly float[] _densities;

    /// <summary>How many cells of each tile are not open: most eyes in a meadow have none near them.</summary>
    private readonly int[] _denseInTile;

    /// <summary>By reach and by how many levels the eyes are up.</summary>
    private readonly Dictionary<(int Reach, int LevelsUp), Views> _views = [];
    private int _lastNumber;

    private FillSight(Vector2 origin, int width, int height, MapTerrain? terrain, ValueList<FillRecord> fills)
    {
        _origin = origin;
        _width = width;
        _height = height;
        _fills = fills;
        _tilesX = (width / TileCells) + 1;
        _middles = new byte[width * height];
        _densities = new float[width * height];
        _denseInTile = new int[_tilesX * ((height / TileCells) + 1)];
        foreach (FillRecord fill in fills)
        {
            _widest = SimMath.Max(_widest, fill.BlocksSight ? fill.FootprintCells : 0);
        }

        if (terrain is not { MaxLevel: > 0 })
        {
            return;
        }

        _levels = new byte[width * height];
        for (int z = 0; z < height; z++)
        {
            for (int x = 0; x < width; x++)
            {
                _levels[(z * width) + x] = (byte)terrain.LevelAt(new Vector3(origin.X + ((x + 0.5f) * FogOfWar.CellSize), 0f, origin.Y + ((z + 0.5f) * FogOfWar.CellSize)));
            }
        }
    }

    /// <summary>For a match with <paramref name="fills"/>, on open ground to begin with; null when none of them blocks sight.</summary>
    public static FillSight? For(Vector2 origin, int width, int height, MapTerrain? terrain, ValueList<FillRecord> fills)
    {
        foreach (FillRecord fill in fills)
        {
            if (fill.BlocksSight)
            {
                return new FillSight(origin, width, height, terrain, fills);
            }
        }

        return null;
    }

    /// <summary>Takes every piece away.</summary>
    public void Clear()
    {
        System.Array.Clear(_middles);
        System.Array.Clear(_densities);
        System.Array.Clear(_denseInTile);
        _views.Clear();
    }

    /// <summary>Notes whether a piece of <paramref name="fill"/> stands at <paramref name="middle"/>. Costs next to nothing when that is known.</summary>
    public void Set(Vector3 middle, FillRecord fill, bool stands)
    {
        int column = Column(middle.X);
        int row = Row(middle.Z);
        if (!fill.BlocksSight || column < 0 || row < 0 || column >= _width || row >= _height)
        {
            return;
        }

        ref byte here = ref _middles[(row * _width) + column];
        byte number = stands ? NumberOf(fill, here) : (byte)0;
        if (here == number)
        {
            return;
        }

        here = number;
        (int minX, int maxX, int minZ, int maxZ) = CellsOf(column, row, fill.FootprintCells);
        for (int z = minZ; z <= maxZ; z++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                ref float density = ref _densities[(z * _width) + x];
                float now = DensityAt(x, z);
                _denseInTile[TileOf(x, z)] += (now > 0f ? 1 : 0) - (density > 0f ? 1 : 0);
                density = now;
            }
        }

        foreach (Views views in _views.Values)
        {
            views.Forget(column, row, fill.FootprintCells);
        }
    }

    /// <summary>What the fills hide from eyes at <paramref name="eyes"/> that see <paramref name="range"/> metres.</summary>
    public FillShade From(Vector3 eyes, float range, int levelsUp)
    {
        int column = SimMath.Clamp(Column(eyes.X), 0, _width - 1);
        int row = SimMath.Clamp(Row(eyes.Z), 0, _height - 1);
        int reach = (int)SimMath.Ceiling((range + CellMargin) / ReachStep) * ReachStep;
        if (!_views.TryGetValue((reach, levelsUp), out Views? views))
        {
            views = new Views(SightRays.Create(reach), _width, _height);
            _views.Add((reach, levelsUp), views);
        }

        ref View? view = ref views.Of(column, row);
        view ??= Look(column, row, levelsUp, views.Rays);
        return new FillShade(view.Seen, view.Number, column, row, reach);
    }

    /// <summary>The Elevation level of the ground at <paramref name="place"/>.</summary>
    public int LevelAt(Vector3 place) => _levels?[(SimMath.Clamp(Row(place.Z), 0, _height - 1) * _width) + SimMath.Clamp(Column(place.X), 0, _width - 1)] ?? 0;

    /// <summary>The cell under <paramref name="place"/>, on the Map or not.</summary>
    public (int X, int Z) CellOf(Vector3 place) => (Column(place.X), Row(place.Z));

    /// <summary>True when any ground under a piece of <paramref name="fill"/> at <paramref name="middle"/> is seen in <paramref name="cells"/>, a fog grid.</summary>
    public bool IsAnySeen(VisibilityState[] cells, Vector3 middle, FillRecord fill)
    {
        (int minX, int maxX, int minZ, int maxZ) = CellsOf(Column(middle.X), Row(middle.Z), fill.FootprintCells);
        for (int z = minZ; z <= maxZ; z++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (cells[(z * _width) + x] == VisibilityState.Visible)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The number of <paramref name="fill"/>. Comparing all that a fill says is dear, and it is nearly always the <paramref name="likely"/> one or the very same record.</summary>
    private byte NumberOf(FillRecord fill, byte likely)
    {
        if (likely > 0 && ReferenceEquals(_fills[likely - 1], fill))
        {
            return likely;
        }

        for (int i = 0; i < _fills.Count; i++)
        {
            if (_fills[i].Id == fill.Id)
            {
                return (byte)(i + 1);
            }
        }

        return 0;
    }

    private View Look(int column, int row, int levelsUp, SightRays rays)
    {
        int number = ++_lastNumber;
        if (IsOpenRound(column, row, rays.Reach))
        {
            return new View(null, number);
        }

        int level = (_levels?[(row * _width) + column] ?? 0) + levelsUp;
        ulong[] seen = new ulong[((rays.Side * rays.Side) + 63) / 64];
        rays.Mark(seen, 0, 0);
        System.ReadOnlySpan<SightRays.Step> steps = rays.Steps;
        int from = 0;
        foreach (int to in rays.Ends)
        {
            float crossed = 0f;
            for (int i = from; i < to; i++)
            {
                SightRays.Step step = steps[i];
                int x = column + step.X;
                int z = row + step.Z;
                if ((uint)x >= (uint)_width || (uint)z >= (uint)_height)
                {
                    break;
                }

                seen[step.Bit >> 6] |= 1UL << (step.Bit & 63);
                int cell = (z * _width) + x;
                float density = _densities[cell];
                if (density > 0f && (_levels == null || _levels[cell] >= level))
                {
                    crossed += density * step.Metres;
                    if (crossed >= 1f - Slack)
                    {
                        break;
                    }
                }
            }

            from = to;
        }

        return new View(seen, number);
    }

    private bool IsOpenRound(int column, int row, int reach)
    {
        for (int z = SimMath.Max(0, row - reach) / TileCells; z <= SimMath.Min(_height - 1, row + reach) / TileCells; z++)
        {
            for (int x = SimMath.Max(0, column - reach) / TileCells; x <= SimMath.Min(_width - 1, column + reach) / TileCells; x++)
            {
                if (_denseInTile[(z * _tilesX) + x] > 0)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>What the densest piece over a cell takes of sight: two of them may overlap.</summary>
    private float DensityAt(int x, int z)
    {
        float densest = 0f;
        for (int row = SimMath.Max(0, z - _widest); row <= SimMath.Min(_height - 1, z + _widest); row++)
        {
            for (int column = SimMath.Max(0, x - _widest); column <= SimMath.Min(_width - 1, x + _widest); column++)
            {
                if (_middles[(row * _width) + column] is > 0 and byte number)
                {
                    FillRecord fill = _fills[number - 1];
                    (int minX, int maxX, int minZ, int maxZ) = CellsOf(column, row, fill.FootprintCells);
                    densest = x >= minX && x <= maxX && z >= minZ && z <= maxZ ? SimMath.Max(densest, 1f / SimMath.Max(Slack, fill.SightDepth)) : densest;
                }
            }
        }

        return densest;
    }

    private (int MinX, int MaxX, int MinZ, int MaxZ) CellsOf(int column, int row, int cells)
    {
        int minX = column - (cells / 2);
        int minZ = row - (cells / 2);
        return (SimMath.Max(0, minX), SimMath.Min(_width - 1, minX + cells - 1), SimMath.Max(0, minZ), SimMath.Min(_height - 1, minZ + cells - 1));
    }

    private int TileOf(int x, int z) => (z / TileCells * _tilesX) + (x / TileCells);

    private int Column(float x) => (int)SimMath.Floor(((x - _origin.X) / FogOfWar.CellSize) + Slack);

    private int Row(float z) => (int)SimMath.Floor(((z - _origin.Y) / FogOfWar.CellSize) + Slack);

    /// <summary>What is seen from one cell; everything where <paramref name="Seen"/> is null.</summary>
    private sealed record View(ulong[]? Seen, int Number);

    /// <summary>What was worked out so far for eyes with one reach on one height.</summary>
    private sealed class Views(SightRays rays, int width, int height)
    {
        private readonly View?[] _from = new View?[width * height];

        public SightRays Rays => rays;

        public ref View? Of(int column, int row) => ref _from[(row * width) + column];

        /// <summary>Forgets what is seen from wherever the piece with its middle on this cell is seen itself.</summary>
        public void Forget(int column, int row, int cells)
        {
            int reach = rays.Reach + cells;
            for (int z = SimMath.Max(0, row - reach); z <= SimMath.Min(height - 1, row + reach); z++)
            {
                for (int x = SimMath.Max(0, column - reach); x <= SimMath.Min(width - 1, column + reach); x++)
                {
                    ref View? view = ref _from[(z * width) + x];
                    if (view != null && SeesAny(view, column - (cells / 2) - x, row - (cells / 2) - z, cells))
                    {
                        view = null;
                    }
                }
            }
        }

        private bool SeesAny(View view, int x, int z, int cells)
        {
            FillShade shade = new(view.Seen, view.Number, 0, 0, rays.Reach);
            for (int dz = 0; dz < cells; dz++)
            {
                for (int dx = 0; dx < cells; dx++)
                {
                    if (!shade.Hides(x + dx, z + dz))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
