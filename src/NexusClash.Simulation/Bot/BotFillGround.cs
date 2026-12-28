using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// The ground round an HQ in a match with a fill, as far as its Side knows it: which ways the pieces close, what it takes to cut one, and which pieces its Workers
/// can walk to. Ground nobody has looked at counts as open. The buildings of the Side stand in the way too; those of others don't, as fighters can remove them.
/// It looks again every few seconds, and works the ways out only when something has changed.
/// </summary>
internal sealed class BotFillGround
{
    /// <summary>How often it looks at the pieces again. It bounds the work, and no tuning.</summary>
    private const int LookEveryTicks = 6 * TickRate.TicksPerSecond;

    /// <summary>What a metre of cutting is measured against: about how far a Worker walks in a second.</summary>
    private const float MetersPerSecond = 3f;

    private readonly Match _match;
    private readonly BuildingState _hq;
    private readonly MapTerrain _terrain;

    /// <summary>On each cell the number of the piece in <see cref="_standing"/> that covers it, counted from 1; 0 for open ground, and <see cref="Built"/> under a building.</summary>
    private readonly int[] _cover;
    private readonly List<DepositState> _standing = [];
    private readonly List<BuildingState> _built = [];
    private readonly HashSet<EntityId> _reachable = [];
    private readonly List<(float Meters, DepositState Piece)> _inReach = [];
    private GroundDistanceField? _open;
    private GroundDistanceField? _cut;
    private bool _hasInReach;
    private long _lookedAt = long.MinValue;
    private int? _seen;

    private const int Built = -1;

    public BotFillGround(Match match, BuildingState hq, MapTerrain terrain)
    {
        _match = match;
        _hq = hq;
        _terrain = terrain;
        _cover = new int[terrain.CellCount];
    }

    /// <summary>Another object whenever something has changed since, and for each HQ and each match one of its own.</summary>
    public object Version { get; private set; } = new();

    /// <summary>The ways that are open.</summary>
    public GroundDistanceField Open => _open ??= GroundDistanceField.Around(_terrain, Ground(_hq.Position, _hq.Footprint), ClearCorners(tolls: null, out _));

    /// <summary>The same where Workers cut their way: each metre of pieces costs as much as they could walk while they clear it.</summary>
    private GroundDistanceField Cut
    {
        get
        {
            if (_cut == null)
            {
                int[] tolls = new int[(_terrain.CellsX + 1) * (_terrain.CellsZ + 1)];
                bool[] clear = ClearCorners(tolls, out int largest);
                _cut = GroundDistanceField.Around(_terrain, Ground(_hq.Position, _hq.Footprint), clear, tolls, largest);
            }

            return _cut;
        }
    }

    /// <summary>The pieces its Side knows to stand, in entity-id order.</summary>
    public IReadOnlyList<DepositState> Standing => _standing;

    /// <summary>Those its Workers can walk to with the metres on foot from the HQ, the nearest first.</summary>
    public IReadOnlyList<(float Meters, DepositState Piece)> InReach
    {
        get
        {
            FindInReach();
            return _inReach;
        }
    }

    public bool IsInReach(EntityId piece)
    {
        FindInReach();
        return _reachable.Contains(piece);
    }

    /// <summary>Looks at the ground again when it is time to.</summary>
    public void Look()
    {
        if (_match.Tick >= _lookedAt && _match.Tick - _lookedAt < LookEveryTicks && _lookedAt != long.MinValue)
        {
            return;
        }

        _lookedAt = _match.Tick;
        _standing.Clear();
        _built.Clear();
        int now = 17;
        foreach (DepositState deposit in _match.Deposits)
        {
            if (deposit.Fill != null && _match.StandsFor(_hq.Side, deposit))
            {
                _standing.Add(deposit);
                now = unchecked((now * 31) + deposit.Id.Value);
            }
        }

        foreach (BuildingState building in _match.Buildings)
        {
            if (building.Side == _hq.Side && building is { IsAlive: true, IsSolid: true, WaitsForGround: false })
            {
                _built.Add(building);
                now = unchecked((now * 31) - building.Id.Value);
            }
        }

        if (now == _seen)
        {
            return;
        }

        _seen = now;
        Version = new object();
        (_open, _cut, _hasInReach) = (null, null, false);
        Array.Clear(_cover);
        for (int i = 0; i < _standing.Count; i++)
        {
            Lay(_standing[i].Position, _standing[i].Footprint, i + 1);
        }

        foreach (BuildingState building in _built)
        {
            Lay(building.Position, building.Footprint, Built);
        }
    }

    /// <summary>
    /// What it takes to get to something with <paramref name="footprint"/> at <paramref name="center"/> by cutting through what can't be walked round; null when nothing helps.
    /// </summary>
    public WayToCut? WayTo(Vector3 center, Vector2 footprint, float reach)
    {
        List<DepositState> pieces = [];
        float seconds = 0f;
        List<int> way = Cut.WayTo(center, footprint, reach);
        foreach (int corner in way)
        {
            DepositState? closing = null;
            bool isKnown = false;
            (int a, int b, int c, int d) = Round(corner);
            foreach (int number in (ReadOnlySpan<int>)[a, b, c, d])
            {
                if (number > 0)
                {
                    closing ??= _standing[number - 1];
                    isKnown |= pieces.Contains(_standing[number - 1]);
                }
            }

            if (closing != null && !isKnown && !IsOpen(a != 0, b != 0, c != 0, d != 0))
            {
                pieces.Add(closing);
                seconds += closing.Fill!.SecondsToRemove;
            }
        }

        return way.Count == 0 ? null : new WayToCut(Cut.ApproachMeters(center, footprint, reach), seconds, pieces);
    }

    /// <summary>
    /// The last point on the open way to <paramref name="target"/> before ground that nobody has looked at, for those who found no way there; null when all of it is known.
    /// </summary>
    public Vector3? LastKnownOnWayTo(Vector3 target, Vector2 footprint, float reach)
    {
        Vector3? last = null;
        foreach (int corner in Open.WayTo(target, footprint, reach))
        {
            Vector3 point = PointAt(corner);
            if (_match.Fog.CellAt(_hq.Side, point) == VisibilityState.Unexplored)
            {
                return last;
            }

            last = point;
        }

        return null;
    }

    /// <summary>The pieces known to stand on the cells of <paramref name="ground"/>, or null when one of the Side's buildings does.</summary>
    /// <param name="found">Gets them; whoever asks often brings the same list along.</param>
    public bool TryFindOn(GroundRect ground, List<DepositState> found)
    {
        found.Clear();
        _terrain.CellRange(new Vector3(ground.Position.X + (ground.Size.X * 0.5f), 0f, ground.Position.Y + (ground.Size.Y * 0.5f)), ground.Size.X * 0.5f, ground.Size.Y * 0.5f, out int minX, out int maxX, out int minZ, out int maxZ);
        for (int z = minZ; z <= maxZ; z++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (!_terrain.IsWalkable(x, z) || _cover[_terrain.Index(x, z)] == Built)
                {
                    return false;
                }

                if (_cover[_terrain.Index(x, z)] is > 0 and int number && !found.Contains(_standing[number - 1]))
                {
                    found.Add(_standing[number - 1]);
                }
            }
        }

        return true;
    }

    private static GroundRect Ground(Vector3 center, Vector2 footprint) => GroundRect.Around(center, footprint);

    private void FindInReach()
    {
        if (_hasInReach)
        {
            return;
        }

        _hasInReach = true;
        _reachable.Clear();
        _inReach.Clear();
        foreach (DepositState piece in _standing)
        {
            float meters = Open.ApproachMeters(piece.Position, piece.Footprint, BuildGrid.CellSize * 0.5f);
            if (!float.IsInfinity(meters))
            {
                _inReach.Add((meters, piece));
                _reachable.Add(piece.Id);
            }
        }

        _inReach.Sort(static (a, b) => a.Meters != b.Meters ? a.Meters.CompareTo(b.Meters) : a.Piece.Id.CompareTo(b.Piece.Id));
    }

    private void Lay(Vector3 center, Vector2 footprint, int number)
    {
        const float Slack = 0.05f;
        _terrain.CellRange(center, (footprint.X * 0.5f) - Slack, (footprint.Y * 0.5f) - Slack, out int minX, out int maxX, out int minZ, out int maxZ);
        for (int z = SimMath.Max(0, minZ); z <= SimMath.Min(_terrain.CellsZ - 1, maxZ); z++)
        {
            for (int x = SimMath.Max(0, minX); x <= SimMath.Min(_terrain.CellsX - 1, maxX); x++)
            {
                _cover[_terrain.Index(x, z)] = number;
            }
        }
    }

    /// <summary>What covers the four cells round a corner that isn't at the edge of the grid.</summary>
    private (int A, int B, int C, int D) Round(int corner)
    {
        int cell = corner - (corner / (_terrain.CellsX + 1));
        return (_cover[cell - _terrain.CellsX - 1], _cover[cell - _terrain.CellsX], _cover[cell - 1], _cover[cell]);
    }

    /// <summary>
    /// Whether anybody can stand on a corner, by which of the four cells round it are covered: beside a piece and past the end of one, and in a gap of one metre, but
    /// neither on the seam of two pieces nor where two touch with their corners.
    /// </summary>
    private static bool IsOpen(bool a, bool b, bool c, bool d) => (a ? 1 : 0) + (b ? 1 : 0) + (c ? 1 : 0) + (d ? 1 : 0) is var covered && (covered < 2 || (covered == 2 && a != d));

    private Vector3 PointAt(int corner) =>
        new(_terrain.Origin.X + (corner % (_terrain.CellsX + 1) * MapTerrain.CellSize), 0f, _terrain.Origin.Y + (corner / (_terrain.CellsX + 1) * MapTerrain.CellSize));

    /// <summary>Which corners a Unit can stand on. With <paramref name="tolls"/> also those on pieces, and what it costs to clear them for that.</summary>
    private bool[] ClearCorners(int[]? tolls, out int largest)
    {
        largest = 0;
        bool[] clear = GroundDistanceField.ClearCorners(_terrain, null);
        int cellsX = _terrain.CellsX;
        for (int z = 1; z < _terrain.CellsZ; z++)
        {
            for (int x = 1; x < cellsX; x++)
            {
                int corner = (z * (cellsX + 1)) + x;
                (int a, int b, int c, int d) = Round(corner);
                if (!clear[corner] || IsOpen(a != 0, b != 0, c != 0, d != 0))
                {
                    continue;
                }

                int number = SimMath.Max(SimMath.Max(a, b), SimMath.Max(c, d));
                if (tolls == null || number <= 0 || !IsOpen(a == Built, b == Built, c == Built, d == Built))
                {
                    clear[corner] = false;
                    continue;
                }

                DepositState piece = _standing[number - 1];
                tolls[corner] = (int)SimMath.Ceiling(piece.Fill!.SecondsToRemove * MetersPerSecond * GroundDistanceField.StraightCost / piece.Footprint.X);
                largest = SimMath.Max(largest, tolls[corner]);
            }
        }

        return clear;
    }
}

/// <summary>A way that is closed until somebody clears it.</summary>
/// <param name="Meters">How long it is, with what the clearing takes as metres that one Worker would walk meanwhile.</param>
/// <param name="SecondsToClear">How long one Worker clears for it.</param>
/// <param name="Pieces">What has to go, the first one from the HQ first; none for a way that is open.</param>
internal sealed record WayToCut(float Meters, float SecondsToClear, List<DepositState> Pieces);
