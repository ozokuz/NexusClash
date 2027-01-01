using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;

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

    private readonly Match _match;
    private readonly BuildingState _hq;
    private readonly MapTerrain _terrain;

    /// <summary>Its pieces are those in <see cref="_standing"/>, in that order.</summary>
    private readonly KnownGround _ground;
    private readonly List<DepositState> _standing = [];
    private readonly List<BuildingState> _built = [];
    private readonly HashSet<EntityId> _reachable = [];
    private readonly List<(float Meters, DepositState Piece)> _inReach = [];
    private GroundDistanceField? _open;
    private GroundDistanceField? _cut;
    private bool _hasInReach;
    private long _lookedAt = long.MinValue;
    private int? _seen;

    public BotFillGround(Match match, BuildingState hq, MapTerrain terrain)
    {
        _match = match;
        _hq = hq;
        _terrain = terrain;
        _ground = new KnownGround(terrain);
    }

    /// <summary>Another object whenever something has changed since, and for each HQ and each match one of its own.</summary>
    public object Version { get; private set; } = new();

    /// <summary>The ways that are open.</summary>
    public GroundDistanceField Open => _open ??= _ground.OpenFrom(new NavFootprint(_hq.Position, _hq.Footprint));

    /// <summary>The same where Workers cut their way: each metre of pieces costs as much as they could walk while they clear it.</summary>
    private GroundDistanceField Cut => _cut ??= _ground.CutFrom(
        [new NavFootprint(_hq.Position, _hq.Footprint)], SecondsFor, _match.Definitions.Rules.ClearingMetersPerSecond);

    private float SecondsFor(int number) => _standing[number].Fill!.SecondsToRemove;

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
        _ground.Lay(_standing.Select(piece => new NavFootprint(piece.Position, piece.Footprint)), _built.Select(building => new NavFootprint(building.Position, building.Footprint)));
    }

    /// <summary>
    /// What it takes to get to something with <paramref name="footprint"/> at <paramref name="center"/> by cutting through what can't be walked round; null when nothing helps.
    /// </summary>
    public WayToCut? WayTo(Vector3 center, Vector2 footprint, float reach)
    {
        List<int> way = Cut.WayTo([new NavFootprint(center, footprint)], reach);
        if (way.Count == 0)
        {
            return null;
        }

        List<DepositState> pieces = _ground.PiecesOn(way, SecondsFor).ConvertAll(number => _standing[number]);
        float seconds = 0f;
        foreach (DepositState piece in pieces)
        {
            seconds += piece.Fill!.SecondsToRemove;
        }

        return new WayToCut(Cut.ApproachMeters(center, footprint, reach), seconds, pieces);
    }

    /// <summary>
    /// The last point on the open way to <paramref name="target"/> before ground that nobody has looked at, for those who found no way there; null when all of it is known.
    /// </summary>
    public Vector3? LastKnownOnWayTo(Vector3 target, Vector2 footprint, float reach)
    {
        Vector3? last = null;
        foreach (int corner in Open.WayTo([new NavFootprint(target, footprint)], reach))
        {
            Vector3 point = _ground.PointAt(corner);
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
                if (!_terrain.IsWalkable(x, z) || _ground.IsBuilt(_terrain.Index(x, z)))
                {
                    return false;
                }

                if (_ground.PieceOn(_terrain.Index(x, z)) is int number && !found.Contains(_standing[number]))
                {
                    found.Add(_standing[number]);
                }
            }
        }

        return true;
    }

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
}

/// <summary>A way that is closed until somebody clears it.</summary>
/// <param name="Meters">How long it is, with what the clearing takes as metres that one Worker would walk meanwhile.</param>
/// <param name="SecondsToClear">How long one Worker clears for it.</param>
/// <param name="Pieces">What has to go, the first one from the HQ first; none for a way that is open.</param>
internal sealed record WayToCut(float Meters, float SecondsToClear, List<DepositState> Pieces);
