using System.Collections.Generic;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Fog;

/// <summary>
/// What one Team sees and remembers: every Map cell's <see cref="VisibilityState"/>, the Deposits
/// it has found with the Yield it last saw in each, the enemy buildings it has found, and its timed
/// reveals of enemies. Every Side of the Team shares it, a Defeated one too; a Team with no Side
/// left keeps it as it was.
/// </summary>
public sealed class TeamFog
{
    private readonly VisibilityState[] _cells;
    private const int StandsEmptyMark = -1;
    private readonly SortedSet<EntityId> _discoveredDeposits = new();
    private readonly SortedDictionary<EntityId, int> _lastSeenYields = new();
    private readonly SortedDictionary<EntityId, int> _lastSeenYouths = new();
    private readonly SortedDictionary<EntityId, RememberedBuilding> _discoveredBuildings = new();
    private readonly SortedDictionary<EntityId, float> _reveals = new();

    internal TeamFog(TeamId team, IReadOnlyList<SideId> sides, int cellCount)
    {
        Team = team;
        Sides = sides;
        _cells = new VisibilityState[cellCount];
    }

    public TeamId Team { get; }

    /// <summary>The Team's Sides in Seat order.</summary>
    public IReadOnlyList<SideId> Sides { get; }

    /// <summary>Every cell of the fog grid, row by row (see <see cref="FogOfWar.CellIndex"/>).</summary>
    public IReadOnlyList<VisibilityState> Cells => _cells;

    /// <summary>The Deposits the Team has seen, in entity-id order.</summary>
    public IReadOnlyCollection<EntityId> DiscoveredDeposits => _discoveredDeposits;

    /// <summary>
    /// The enemy buildings the Team has seen and not since seen gone, in entity-id order: one
    /// destroyed out of sight stays until the Team sees its spot again.
    /// </summary>
    public IReadOnlyCollection<EntityId> DiscoveredBuildings => _discoveredBuildings.Keys;

    /// <summary>The enemies the Team sees for a while whatever its sight, with the seconds left.</summary>
    public IReadOnlyDictionary<EntityId, float> Reveals => _reveals;

    internal VisibilityState[] MutableCells => _cells;
    internal SortedSet<EntityId> MutableDiscoveredDeposits => _discoveredDeposits;
    internal SortedDictionary<EntityId, int> MutableLastSeenYields => _lastSeenYields;
    internal SortedDictionary<EntityId, RememberedBuilding> MutableDiscoveredBuildings => _discoveredBuildings;
    internal SortedDictionary<EntityId, float> MutableReveals => _reveals;

    public bool HasDiscoveredDeposit(EntityId deposit) => _discoveredDeposits.Contains(deposit);

    public bool HasDiscoveredBuilding(EntityId building) => _discoveredBuildings.ContainsKey(building);

    /// <summary>How the Team last saw found enemy building <paramref name="building"/>, which may be gone since.</summary>
    public bool TryGetRememberedBuilding(EntityId building, out RememberedBuilding remembered) =>
        _discoveredBuildings.TryGetValue(building, out remembered!);

    /// <summary>The Yield the Team last saw in <paramref name="deposit"/>; it stays as it was while the Deposit is out of sight.</summary>
    public bool TryGetLastSeenYield(EntityId deposit, out int yield)
    {
        bool isKnown = _lastSeenYields.TryGetValue(deposit, out yield);
        yield = SimMath.Max(0, yield);
        return isKnown;
    }

    /// <summary>True when <paramref name="deposit"/> stood when the Team last saw it, also one that never held anything.</summary>
    public bool RemembersStanding(EntityId deposit) => _lastSeenYields.TryGetValue(deposit, out int seen) && seen != 0;

    /// <summary>Goes up whenever <see cref="RemembersStanding"/> has another answer for some Deposit. Not state: only whether it is the same as before says anything.</summary>
    internal long StandingVersion { get; private set; }

    /// <summary>True when nothing was left of <paramref name="deposit"/> when the Team last saw it.</summary>
    public bool RemembersGone(EntityId deposit) => _lastSeenYields.TryGetValue(deposit, out int seen) && seen == 0;

    /// <summary>How the Team last saw <paramref name="deposit"/>: young, planted or neither.</summary>
    public DepositYouth LastSeenYouthOf(EntityId deposit) => _lastSeenYouths.TryGetValue(deposit, out int youth) ? (DepositYouth)youth : DepositYouth.None;

    /// <summary>What the Team would learn something about if it saw it now. Not state: <see cref="FogOfWar"/> keeps it up.</summary>
    internal StaleDeposits Stale { get; } = new();

    /// <summary>
    /// True when seeing <paramref name="deposit"/> as it is now would tell the Team something. An empty one says nothing to who never found it, except
    /// that a gap in a wood lets it see on: a LAN Guest has to be told, or it would take that piece to stand.
    /// </summary>
    internal bool IsStale(DepositState deposit)
    {
        bool isFound = HasDiscoveredDeposit(deposit.Id);
        return isFound
            ? !_lastSeenYields.TryGetValue(deposit.Id, out int seen) || seen != MemoryOf(deposit.RemainingYield, deposit.StandsEmpty) || LastSeenYouthOf(deposit.Id) != deposit.Youth
            : !deposit.IsDepleted || deposit.Fill is { BlocksSight: true };
    }

    /// <summary>What the last-seen Yields hold for a Deposit: its Yield, or <see cref="StandsEmptyMark"/> for one that holds nothing and stands all the same.</summary>
    internal static int MemoryOf(int yield, bool standsEmpty) => standsEmpty ? StandsEmptyMark : yield;

    /// <summary>Remembers <paramref name="deposit"/> as it is now, for a Team that sees it.</summary>
    internal void NoteDeposit(DepositState deposit)
    {
        bool stood = RemembersStanding(deposit.Id);
        _discoveredDeposits.Add(deposit.Id);
        _lastSeenYields[deposit.Id] = MemoryOf(deposit.RemainingYield, deposit.StandsEmpty);
        StandingVersion += stood != RemembersStanding(deposit.Id) ? 1 : 0;
        if (deposit.Youth != DepositYouth.None)
        {
            _lastSeenYouths[deposit.Id] = (int)deposit.Youth;
        }
        else
        {
            _lastSeenYouths.Remove(deposit.Id);
        }
    }

    internal void Walk(IStateWalker walker, bool hasTiers, bool hasYoung)
    {
        WalkCells(walker);
        WalkIds(walker, _discoveredDeposits);
        WalkNumbers(walker, _lastSeenYields);
        StandingVersion += walker.IsReading ? 1 : 0;
        if (hasYoung)
        {
            WalkNumbers(walker, _lastSeenYouths);
        }

        WalkRemembered(walker, _discoveredBuildings, hasTiers);
        int revealCount = _reveals.Count;
        walker.Walk(ref revealCount);
        if (walker.IsReading)
        {
            _reveals.Clear();
            for (int i = 0; i < revealCount; i++)
            {
                int id = 0;
                float seconds = 0f;
                walker.Walk(ref id);
                walker.Walk(ref seconds);
                _reveals.Add(new EntityId(id), seconds);
            }
        }
        else
        {
            foreach (KeyValuePair<EntityId, float> pair in _reveals)
            {
                int id = pair.Key.Value;
                float seconds = pair.Value;
                walker.Walk(ref id);
                walker.Walk(ref seconds);
            }
        }
    }

    /// <summary>The cells as runs of one state: the run count, then each run's state and length.</summary>
    private void WalkCells(IStateWalker walker)
    {
        if (walker.IsReading)
        {
            int runs = 0;
            walker.Walk(ref runs);
            int index = 0;
            for (int r = 0; r < runs; r++)
            {
                int state = 0;
                int length = 0;
                walker.Walk(ref state);
                walker.Walk(ref length);
                for (int i = 0; i < length; i++)
                {
                    _cells[index++] = (VisibilityState)state;
                }
            }

            return;
        }

        int runCount = 0;
        for (int i = 0; i < _cells.Length; i++)
        {
            if (i == 0 || _cells[i] != _cells[i - 1])
            {
                runCount++;
            }
        }

        walker.Walk(ref runCount);
        int start = 0;
        while (start < _cells.Length)
        {
            int end = start + 1;
            while (end < _cells.Length && _cells[end] == _cells[start])
            {
                end++;
            }

            int state = (int)_cells[start];
            int length = end - start;
            walker.Walk(ref state);
            walker.Walk(ref length);
            start = end;
        }
    }

    private static void WalkRemembered(IStateWalker walker, SortedDictionary<EntityId, RememberedBuilding> buildings, bool hasTiers)
    {
        int count = buildings.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            buildings.Clear();
            for (int i = 0; i < count; i++)
            {
                var read = RememberedBuilding.Walk(walker, null, out EntityId id, hasTiers: hasTiers);
                buildings.Add(id, read);
            }

            return;
        }

        foreach (KeyValuePair<EntityId, RememberedBuilding> pair in buildings)
        {
            RememberedBuilding.Walk(walker, pair.Value, out _, pair.Key, hasTiers);
        }
    }

    private static void WalkNumbers(IStateWalker walker, SortedDictionary<EntityId, int> numbers)
    {
        int count = numbers.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            numbers.Clear();
            for (int i = 0; i < count; i++)
            {
                int id = 0;
                int number = 0;
                walker.Walk(ref id);
                walker.Walk(ref number);
                numbers.Add(new EntityId(id), number);
            }

            return;
        }

        foreach (KeyValuePair<EntityId, int> pair in numbers)
        {
            int id = pair.Key.Value;
            int number = pair.Value;
            walker.Walk(ref id);
            walker.Walk(ref number);
        }
    }

    private static void WalkIds(IStateWalker walker, SortedSet<EntityId> ids)
    {
        int count = ids.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            ids.Clear();
            for (int i = 0; i < count; i++)
            {
                int id = 0;
                walker.Walk(ref id);
                ids.Add(new EntityId(id));
            }

            return;
        }

        foreach (EntityId entity in ids)
        {
            int id = entity.Value;
            walker.Walk(ref id);
        }
    }
}
