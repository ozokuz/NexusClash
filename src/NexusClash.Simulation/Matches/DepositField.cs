using System.Collections;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Every Deposit of a match in entity-id order, and what finds the few that matter among thousands: those near a place, those that grow or
/// wait to come back, and those that changed since somebody last asked (<see cref="Follow"/>). Every Deposit reports its own changes here, so
/// nobody who changes one has to think of it. Only the Deposits themselves are state: the rest follows from them, also after a restore.
/// </summary>
internal sealed class DepositField : IReadOnlyList<DepositState>
{
    private const float SquareSize = 4f;

    /// <summary>More than what rounding can take from a distance.</summary>
    private const float Margin = 0.1f;

    private readonly List<DepositState> _all = [];
    private readonly Dictionary<EntityId, DepositState> _byId = [];
    private readonly DepositGrowthRecord? _growth;
    private readonly List<DepositState> _growing = [];
    private readonly HashSet<EntityId> _growingIds = [];
    private readonly List<DepositChanges> _followers = [];
    private readonly Vector2 _origin;
    private readonly int _width;
    private readonly int _height;
    private readonly Vector2 _largestHalf;
    private readonly List<DepositState>?[] _squares;

    // The stumps alone, by the same squares: Units look for them all the time.
    private readonly HashSet<EntityId> _stumpIds = [];
    private readonly List<DepositState>?[] _stumps;
    private bool _isGrowingSorted = true;
    private readonly HashSet<EntityId> _standingPieces = [];

    /// <param name="mapSize">The size of the Map in metres, X by Z.</param>
    /// <param name="growth">How Deposits grow in the match; null where none does.</param>
    /// <param name="largestFootprint">No Deposit of the match covers more than this, X by Z in metres.</param>
    public DepositField(Vector2 mapSize, DepositGrowthRecord? growth, Vector2 largestFootprint)
    {
        _largestHalf = largestFootprint * 0.5f;
        _growth = growth;
        _origin = mapSize * -0.5f;
        _width = SimMath.Max(1, (int)SimMath.Ceiling(mapSize.X / SquareSize));
        _height = SimMath.Max(1, (int)SimMath.Ceiling(mapSize.Y / SquareSize));
        _squares = new List<DepositState>?[_width * _height];
        _stumps = new List<DepositState>?[_width * _height];
    }

    public int Count => _all.Count;

    /// <summary>Goes up whenever a piece of a fill falls or stands again. Not state: only whether it is the same as before says anything.</summary>
    public long StandingVersion { get; private set; }

    public DepositState this[int index] => _all[index];

    public bool TryGet(EntityId id, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out DepositState? deposit) => _byId.TryGetValue(id, out deposit);

    /// <summary>Takes in <paramref name="deposit"/>, whose id is higher than those of all that are there.</summary>
    public void Add(DepositState deposit)
    {
        _all.Add(deposit);
        _byId.Add(deposit.Id, deposit);
        (_squares[SquareOf(deposit)] ??= []).Add(deposit);
        deposit.Field = this;
        NoteChanged(deposit);
    }

    /// <summary>Forgets all of them, for a restore that brings its own.</summary>
    public void Clear()
    {
        _all.Clear();
        _byId.Clear();
        _growing.Clear();
        _growingIds.Clear();
        System.Array.Clear(_squares);
        _stumpIds.Clear();
        System.Array.Clear(_stumps);
        _standingPieces.Clear();
        StandingVersion++;
        foreach (DepositChanges follower in _followers)
        {
            follower.StartOver();
        }
    }

    /// <summary>
    /// The Deposits whose middle lies up to <paramref name="reachX"/> and <paramref name="reachZ"/> from <paramref name="place"/>, empty ones too, in
    /// entity-id order. A few further off may be among them, so whoever asks still measures.
    /// </summary>
    public IReadOnlyList<DepositState> Near(Vector3 place, float reachX, float reachZ)
    {
        int minX = SquareAt(place.X - reachX - Margin - _origin.X, _width);
        int maxX = SquareAt(place.X + reachX + Margin - _origin.X, _width);
        int minZ = SquareAt(place.Z - reachZ - Margin - _origin.Y, _height);
        int maxZ = SquareAt(place.Z + reachZ + Margin - _origin.Y, _height);
        List<DepositState>? found = null;
        for (int z = minZ; z <= maxZ; z++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (_squares[(z * _width) + x] is List<DepositState> here)
                {
                    (found ??= []).AddRange(here);
                }
            }
        }

        found?.Sort(static (a, b) => a.Id.CompareTo(b.Id));
        return found ?? (IReadOnlyList<DepositState>)[];
    }

    /// <summary>
    /// The Deposits whose footprint may reach into the rectangle <paramref name="halfX"/> and <paramref name="halfZ"/> to each side of <paramref name="center"/>, however
    /// large they are, empty ones too, in entity-id order. A few beside it may be among them.
    /// </summary>
    public IReadOnlyList<DepositState> Touching(Vector3 center, float halfX, float halfZ) => Near(center, halfX + _largestHalf.X, halfZ + _largestHalf.Y);

    /// <summary>As <see cref="Near(Vector3, float, float)"/>, for a circle.</summary>
    public IReadOnlyList<DepositState> Near(Vector3 place, float radius) => Near(place, radius, radius);

    /// <summary>Has every stump start its time again that somebody at <paramref name="place"/> stands on or beside.</summary>
    public void PassStumps(Vector3 place)
    {
        if (_growth == null || _stumpIds.Count == 0)
        {
            return;
        }

        Vector2 reach = _largestHalf + new Vector2(_growth.PathMargin + Margin);
        int maxX = SquareAt(place.X + reach.X - _origin.X, _width);
        int maxZ = SquareAt(place.Z + reach.Y - _origin.Y, _height);
        for (int z = SquareAt(place.Z - reach.Y - _origin.Y, _height); z <= maxZ; z++)
        {
            for (int x = SquareAt(place.X - reach.X - _origin.X, _width); x <= maxX; x++)
            {
                foreach (DepositState stump in _stumps[(z * _width) + x] ?? [])
                {
                    if (IsPassedAt(stump.Position, stump.Footprint, place, _growth.PathMargin))
                    {
                        stump.StartReturnAgain(_growth);
                    }
                }
            }
        }
    }

    /// <summary>True when somebody at <paramref name="place"/> walks over the empty place of a piece at <paramref name="stump"/> or right beside it.</summary>
    internal static bool IsPassedAt(Vector3 stump, Vector2 footprint, Vector3 place, float margin) =>
        SimMath.Abs(place.X - stump.X) <= (footprint.X * 0.5f) + margin && SimMath.Abs(place.Z - stump.Z) <= (footprint.Y * 0.5f) + margin;

    /// <summary>
    /// Lets those grow that can, in entity-id order, and puts those into <paramref name="due"/> that are empty and may come back now, and into <paramref name="stumps"/>
    /// the stumps that have a shoot or may get one.
    /// </summary>
    public void Grow(float seconds, bool isStormOn, List<DepositState> due, List<DepositState> stumps)
    {
        if (_growth == null)
        {
            return;
        }

        if (!_isGrowingSorted)
        {
            _growing.Sort(static (a, b) => a.Id.CompareTo(b.Id));
            _isGrowingSorted = true;
        }

        int kept = 0;
        for (int i = 0; i < _growing.Count; i++)
        {
            DepositState deposit = _growing[i];
            if (deposit.Tick(_growth, seconds, isStormOn))
            {
                (deposit.Fill != null ? stumps : due).Add(deposit);
            }

            if (deposit.HasTimeAhead(_growth, seconds))
            {
                _growing[kept++] = deposit;
            }
            else
            {
                _growingIds.Remove(deposit.Id);
            }
        }

        _growing.RemoveRange(kept, _growing.Count - kept);
    }

    /// <summary>From now on what is returned collects the Deposits that change or come, all that are there to begin with.</summary>
    public DepositChanges Follow()
    {
        DepositChanges follower = new();
        _followers.Add(follower);
        foreach (DepositState deposit in _all)
        {
            follower.Note(deposit);
        }

        return follower;
    }

    /// <summary>To be called by <paramref name="deposit"/> whenever its Yield or its youth is another, or it has given something.</summary>
    public void NoteChanged(DepositState deposit)
    {
        if (_growth != null && deposit.HasTimeAhead(_growth, TickRate.TickSeconds) && _growingIds.Add(deposit.Id))
        {
            _growing.Add(deposit);
            _isGrowingSorted = false;
        }

        if (deposit.Fill != null && (deposit.IsDepleted ? _standingPieces.Remove(deposit.Id) : _standingPieces.Add(deposit.Id)))
        {
            StandingVersion++;
        }

        if (deposit.Fill != null && _growth != null)
        {
            NoteStump(deposit);
        }

        foreach (DepositChanges follower in _followers)
        {
            follower.Note(deposit);
        }
    }

    private void NoteStump(DepositState deposit)
    {
        if (!deposit.IsStump)
        {
            if (_stumpIds.Remove(deposit.Id))
            {
                _stumps[SquareOf(deposit)]!.Remove(deposit);
            }
        }
        else if (_stumpIds.Add(deposit.Id))
        {
            (_stumps[SquareOf(deposit)] ??= []).Add(deposit);
        }
    }

    public List<DepositState>.Enumerator GetEnumerator() => _all.GetEnumerator();

    IEnumerator<DepositState> IEnumerable<DepositState>.GetEnumerator() => _all.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => _all.GetEnumerator();

    private int SquareOf(DepositState deposit) => (SquareAt(deposit.Position.Z - _origin.Y, _height) * _width) + SquareAt(deposit.Position.X - _origin.X, _width);

    /// <summary>What lies off the Map counts to the square at its edge.</summary>
    private static int SquareAt(float offset, int count) => SimMath.Clamp((int)SimMath.Floor(offset / SquareSize), 0, count - 1);
}
