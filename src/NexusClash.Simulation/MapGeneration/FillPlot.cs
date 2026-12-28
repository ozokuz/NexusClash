using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.MapGeneration;

/// <summary>
/// One try at a fill, step by step: <see cref="TryKeepOpen"/> lays the clearings and ways, <see cref="Cover"/> chooses the ground between them, and <see cref="Plant"/> puts the pieces there.
/// Ways are walked from corner to corner of the grid, as a Unit's middle does (<see cref="GroundDistanceField"/>).
/// </summary>
internal sealed partial class FillPlot
{
    private readonly MapDraft _draft;
    private readonly MapTerrain _terrain;
    private readonly FillLayoutRules _layout;
    private readonly FillGround _ground;
    private readonly MapRandom _random;
    private readonly FillDensity _density;
    private readonly int _featureSize;
    private readonly int _cellsX;
    private readonly int _cellsZ;
    private readonly int _cornersX;

    /// <summary>Whether woods or open country come easily at a spot, and small whims of the ground.</summary>
    private readonly double[] _lie;
    private readonly double[] _ragged;

    /// <summary>Where a way would rather not go, so that it winds.</summary>
    private readonly double[] _drift;

    /// <summary>Cells where nothing may grow.</summary>
    private readonly bool[] _open;
    private readonly List<FillWay> _ways = [];
    private bool[] _keptOpen = [];
    private bool[] _keptJoined = [];

    public FillPlot(MapDraft draft, FillRecord fill, FillDensity density, FillGround ground, MapRandom random)
    {
        _draft = draft;
        _terrain = draft.Terrain;
        _layout = draft.Rules.FillLayout;
        _ground = ground;
        _random = random;
        Fill = fill;
        _cellsX = _terrain.CellsX;
        _cellsZ = _terrain.CellsZ;
        _cornersX = _cellsX + 1;
        _density = density;
        _featureSize = _layout.FeatureSizeAt(density);
        _lie = FillNoise.Make(random, _cellsX, _cellsZ, _featureSize);
        _ragged = FillNoise.Make(random, _cellsX, _cellsZ, RaggedSize);
        _drift = FillNoise.Make(random, _cellsX, _cellsZ, 2 * _featureSize);
        _open = new bool[_terrain.CellCount];
        _covered = new bool[_terrain.CellCount];
        _closed = new bool[_terrain.CellCount];
        _planted = new bool[_terrain.CellCount];
        _starts = new bool[_terrain.CellCount];
    }

    /// <summary>Why a Map is given up whose ground has no two ways between two HQs, such as one on a plateau with a single Ramp. Another draw doesn't help it.</summary>
    internal const string NoTwoWays = "Two HQs have no two separate ways between them.";

    /// <summary>How many cells it is from one whim of the ground to the next.</summary>
    private const int RaggedSize = 4;

    public FillRecord Fill { get; }

    /// <summary>Keeps the clearings, the ways between the HQs and a path to everything else open. False when the ground has no two ways between two HQs.</summary>
    /// <param name="clearings">How far round each HQ, in Seat order.</param>
    public bool TryKeepOpen(float[] clearings, out MapFailure failure)
    {
        for (int i = 0; i < clearings.Length; i++)
        {
            OpenRound(_draft.HqPosition(_draft.Sides[i]), clearings[i], isRagged: true);
        }

        foreach ((Vector3 center, float radius) in _ground.Clearings)
        {
            OpenRound(center, radius, isRagged: false);
        }

        foreach (GroundRect kept in _ground.Kept)
        {
            Vector2 middle = kept.Position + (kept.Size * 0.5f);
            _terrain.CellRange(new Vector3(middle.X, 0f, middle.Y), kept.Size.X * 0.5f, kept.Size.Y * 0.5f, out int minX, out int maxX, out int minZ, out int maxZ);
            for (int z = SimMath.Max(0, minZ); z <= SimMath.Min(_cellsZ - 1, maxZ); z++)
            {
                for (int x = SimMath.Max(0, minX); x <= SimMath.Min(_cellsX - 1, maxX); x++)
                {
                    _open[_terrain.Index(x, z)] = true;
                }
            }
        }

        foreach ((int from, int to) in _ground.Ring)
        {
            if (!TryLayWays(from, to, clearings))
            {
                failure = NoTwoWays;
                return false;
            }
        }

        int first = CornerOf(_draft.HqPosition(_draft.Sides[0]));
        Spread(first);
        List<Vector3> meadows = LayMeadows(clearings);
        foreach (FillGround.Errand errand in _ground.Errands)
        {
            if (!TryLeadTo(errand))
            {
                failure = "Not everything can be reached between what covers the Map.";
                return false;
            }
        }

        foreach (Vector3 meadow in meadows)
        {
            TryLeadTo(new FillGround.Errand(meadow, Vector2.Zero, MapTerrain.CellSize));
        }

        Remember();
        failure = MapFailure.None;
        return true;
    }

    /// <summary>Remembers what <see cref="TryKeepOpen"/> left open, for <see cref="Restart"/>.</summary>
    private void Remember()
    {
        _keptOpen = [.. _open];
        _keptJoined = [.. _joined!];
    }

    /// <summary>Takes away what grew, so that the same clearings and ways can be covered again.</summary>
    public void Restart()
    {
        _keptOpen.CopyTo(_open, 0);
        _joined = [.. _keptJoined];
        Array.Clear(_planted);
        Array.Clear(_starts);
        _pieces.Clear();
    }

    /// <summary>Opens the ground within <paramref name="radius"/> of a spot, as far as somebody there is on the same ground.</summary>
    private void OpenRound(Vector3 center, float radius, bool isRagged)
    {
        float most = isRagged ? radius * 1.1f : radius;
        _terrain.CellRange(center, most, most, out int minX, out int maxX, out int minZ, out int maxZ);
        for (int z = SimMath.Max(0, minZ); z <= SimMath.Min(_cellsZ - 1, maxZ); z++)
        {
            for (int x = SimMath.Max(0, minX); x <= SimMath.Min(_cellsX - 1, maxX); x++)
            {
                int cell = _terrain.Index(x, z);
                Vector3 at = _terrain.CellCenter(x, z);
                double reach = isRagged ? radius * (0.9 + (0.2 * _ragged[cell])) : radius;
                if (((at.X - center.X) * (at.X - center.X)) + ((at.Z - center.Z) * (at.Z - center.Z)) < reach * reach)
                {
                    _open[cell] = true;
                }
            }
        }
    }

    public GeneratedFill Finish()
    {
        // Closing gaps and cutting back may have left some.
        OpenNarrow();
        int inside = 0;
        int covered = 0;
        for (int i = 0; i < _terrain.CellCount; i++)
        {
            inside += _terrain.IsInside(i) ? 1 : 0;
            covered += _covered[i] ? 1 : 0;
        }

        return new GeneratedFill(
            Fill, _density, [.. _pieces.Select(MiddleOf)], _covered, _closed, _ways, (int)((long)covered * 1000 / SimMath.Max(1, inside)));
    }

    private int CornerOf(Vector3 at)
    {
        Vector2 origin = _terrain.Origin;
        int x = SimMath.Clamp((int)SimMath.Round((at.X - origin.X) / MapTerrain.CellSize), 0, _cellsX);
        int z = SimMath.Clamp((int)SimMath.Round((at.Z - origin.Y) / MapTerrain.CellSize), 0, _cellsZ);
        return (z * _cornersX) + x;
    }

    private Vector3 AtCorner(int corner) =>
        new(_terrain.Origin.X + (corner % _cornersX * MapTerrain.CellSize), 0f, _terrain.Origin.Y + (corner / _cornersX * MapTerrain.CellSize));

    private static float FlatDistance(Vector3 a, Vector3 b) => SimMath.Length(new Vector2(a.X - b.X, a.Z - b.Z));
}
