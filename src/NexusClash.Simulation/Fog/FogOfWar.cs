using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Fog;

/// <summary>
/// The match's Fog of war: one <see cref="TeamFog"/> per Team on a grid of one-metre cells over the
/// Map. Each <see cref="Tick"/> counts the timed reveals down, then works out what each Team sees
/// from its Sides' live Units and buildings (a cliff blocks sight uphill, a wood after a few metres), downgrading cells it no
/// longer sees to Explored, and records the Deposits (with their Yield) and enemy buildings it sees.
/// Sight questions (<see cref="IsVisible"/>, <see cref="IsVisibleTo"/>, <see cref="CanTarget"/>)
/// are answered from where things stand now, edge to edge, not from the grid.
/// </summary>
public sealed partial class FogOfWar
{
    /// <summary>How far past its sight range a source still sees, so things right on the edge count.</summary>
    private const float SightSlack = 0.05f;

    private readonly Match _match;
    private readonly TeamFog[] _teams;
    private readonly TeamFog?[] _teamOfSide = new TeamFog?[SideIds.All.Count];
    private readonly HashSet<SideId> _sidesKnowingEnemyHqs;
    private readonly List<SightSource> _sources = new();

    /// <summary>The Team <see cref="_sources"/> already holds while nothing moves (<see cref="WhileNothingMoves"/>).</summary>
    private TeamFog? _gatheredTeam;
    private bool _isStill;

    /// <summary>Where <see cref="_sources"/> reach while nothing moves: then there are many questions about the same ones.</summary>
    private readonly SightIndex _index;
    private readonly List<int> _nearSources = new();
    private readonly List<EntityId> _forgotten = new();
    private readonly Dictionary<TeamId, BuildingSightCache> _buildingSight = new();
    private VisibilityState[]? _scratch;

    /// <summary>The Deposits that changed since the last <see cref="TakeChangedDeposits"/>; null where nobody asks.</summary>
    private readonly DepositChanges? _changedDeposits;
    private readonly List<DepositState> _seenDeposits = new();

    /// <summary>What woods and rock fields hide, as of the last <see cref="TakeChangedDeposits"/>; null in a match where they hide nothing.</summary>
    private readonly FillSight? _fills;

    internal FogOfWar(Match match, DepositField deposits)
    {
        _match = match;
        Enabled = match.Settings.FogOfWar;
        Vector2 size = match.Map?.Size ?? match.Settings.MapSize;
        (Width, Height, Origin) = SightStamp.GridFor(size);
        _index = new SightIndex(Origin, Width, Height);
        _fills = FillSight.For(Origin, Width, Height, match.Map?.Terrain, match.Environment.Fills);
        _changedDeposits = Enabled || _fills != null ? deposits.Follow() : null;
        _sidesKnowingEnemyHqs = new HashSet<SideId>(match.Settings.SidesKnowingEnemyHqs);

        List<TeamFog> teams = new();
        foreach (SideId side in MatchFormats.Sides(match.Settings.Format))
        {
            IReadOnlyList<SideId> allies = MatchFormats.AlliesOf(match.Settings.Format, side);
            if (allies[0] != side)
            {
                continue;
            }

            TeamFog team = new(MatchFormats.TeamOf(match.Settings.Format, side), allies, Width * Height);
            teams.Add(team);
            foreach (SideId ally in allies)
            {
                _teamOfSide[(int)ally] = team;
            }
        }

        _teams = [.. teams];
    }

    /// <summary>The one-metre cell size of the fog grid.</summary>
    public const float CellSize = MapTerrain.CellSize;

    /// <summary>False when the match plays without Fog of war: everything is seen and nothing changes.</summary>
    public bool Enabled { get; }

    /// <summary>True in a match whose woods or rock fields hide what is behind them.</summary>
    internal bool IsSightBlockedByFills => _fills != null;

    /// <summary>The fog grid over a Map of <paramref name="mapSize"/> metres (X by Z): cells across, cells down and the corner of cell (0, 0).</summary>
    public static (int Width, int Height, Vector2 Origin) GridFor(Vector2 mapSize) => SightStamp.GridFor(mapSize);

    /// <summary>Cells across the Map (X).</summary>
    public int Width { get; }

    /// <summary>Cells down the Map (Z).</summary>
    public int Height { get; }

    /// <summary>The Map's corner at cell (0, 0), in world X and Z.</summary>
    public Vector2 Origin { get; }

    /// <summary>Every Team's fog, in Team order.</summary>
    public IReadOnlyList<TeamFog> Teams => _teams;

    /// <summary>The fog the Team shares that <paramref name="side"/> is on now; for a Branch its owner's.</summary>
    public TeamFog TeamOf(SideId side) =>
        _teamOfSide[(int)_match.OwnerOf(side)] ?? throw new ArgumentOutOfRangeException(nameof(side), side, "The Side does not play this match.");

    /// <summary>True when <paramref name="side"/> knows where the enemy starting HQs are from the start (a Bot's Side).</summary>
    public bool KnowsEnemyHqs(SideId side) => _sidesKnowingEnemyHqs.Contains(side);

    /// <summary>The grid cell holding <paramref name="position"/>; false when it is off the Map.</summary>
    public bool TryGetCell(Vector3 position, out int x, out int z)
    {
        x = (int)SimMath.Floor((position.X - Origin.X) / CellSize);
        z = (int)SimMath.Floor((position.Z - Origin.Y) / CellSize);
        return x >= 0 && x < Width && z >= 0 && z < Height;
    }

    /// <summary>The index of cell (<paramref name="x"/>, <paramref name="z"/>) in <see cref="TeamFog.Cells"/>.</summary>
    public int CellIndex(int x, int z) => z * Width + x;

    /// <summary>What <paramref name="side"/>'s Team has of <paramref name="position"/>'s cell: Unexplored off the Map.</summary>
    public VisibilityState CellAt(SideId side, Vector3 position)
    {
        if (!Enabled)
        {
            return VisibilityState.Visible;
        }

        return TryGetCell(position, out int x, out int z) ? TeamOf(side).Cells[CellIndex(x, z)] : VisibilityState.Unexplored;
    }

    /// <summary>Counts the timed reveals down by <paramref name="seconds"/>, then works out what every Team sees (<see cref="Refresh"/>).</summary>
    public void Tick(float seconds)
    {
        if (!Enabled)
        {
            return;
        }

        if (seconds > 0f)
        {
            foreach (TeamFog team in _teams)
            {
                AdvanceReveals(team, seconds);
            }
        }

        Refresh();
    }

    /// <summary>
    /// Works out what every Team sees now and what it remembers, without counting reveals down. The
    /// tick does it; staging and tests call it after moving things outside a tick.
    /// </summary>
    public void Refresh()
    {
        if (!Enabled)
        {
            return;
        }

        TakeChangedDeposits();
        foreach (TeamFog team in _teams)
        {
            RefreshTeam(team);
        }
    }

    /// <summary>Tells every Team's <see cref="TeamFog.Stale"/> which Deposits are not what the Team remembers any more, and what woods hide now that some of them fell or came back.</summary>
    private void TakeChangedDeposits()
    {
        if (_changedDeposits is not { HasStartedOver: true } and not { Changed.Count: > 0 })
        {
            return;
        }

        if (_fills != null)
        {
            if (_changedDeposits.HasStartedOver)
            {
                _fills.Clear();
            }

            foreach (DepositState deposit in _changedDeposits.Changed)
            {
                if (deposit.Fill is FillRecord fill)
                {
                    _fills.Set(deposit.Position, fill, !deposit.IsDepleted);
                }
            }
        }

        foreach (TeamFog team in Enabled ? _teams : [])
        {
            if (_changedDeposits.HasStartedOver)
            {
                team.Stale.Clear();
            }

            foreach (DepositState deposit in _changedDeposits.Changed)
            {
                team.Stale.Set(deposit, _index.TileOf(deposit.Position), team.IsStale(deposit));
            }
        }

        _changedDeposits.Clear();
    }

    /// <summary>
    /// Shows <paramref name="target"/> to <paramref name="viewer"/>'s Team for <paramref name="seconds"/>
    /// whatever its sight (a shot from High ground or out of a wood gives the shooter away). A longer reveal already
    /// running stays.
    /// </summary>
    public void Reveal(SideId viewer, EntityId target, float seconds)
    {
        if (!Enabled || seconds <= 0f || viewer == SideId.Neutral || !TryGetSide(target, out SideId targetSide) || AreAllies(targetSide, viewer))
        {
            return;
        }

        SortedDictionary<EntityId, float> reveals = TeamOf(viewer).MutableReveals;
        reveals[target] = reveals.TryGetValue(target, out float existing) ? SimMath.Max(existing, seconds) : seconds;
    }

    /// <summary>Marks every cell <paramref name="side"/>'s Team has not seen Explored and finds every Deposit for it (a debug command).</summary>
    public void ExploreAll(SideId side)
    {
        TeamFog team = TeamOf(side);
        VisibilityState[] cells = team.MutableCells;
        for (int i = 0; i < cells.Length; i++)
        {
            if (cells[i] == VisibilityState.Unexplored)
            {
                cells[i] = VisibilityState.Explored;
            }
        }

        foreach (DepositState deposit in _match.Deposits)
        {
            if (!deposit.IsDepleted)
            {
                team.NoteDeposit(deposit);
            }
        }
    }

    /// <summary>Every Team knows of <paramref name="deposit"/>, as everybody saw where it would come down.</summary>
    internal void DiscoverForAll(DepositState deposit)
    {
        if (!Enabled)
        {
            return;
        }

        HashSet<TeamFog> told = [];
        foreach (TeamFog? team in _teamOfSide)
        {
            if (team != null && told.Add(team))
            {
                team.NoteDeposit(deposit);
            }
        }
    }

    /// <summary>Gives each Side that knows the enemy starting HQs those HQs as found buildings; the match calls it once its HQs stand.</summary>
    internal void DiscoverKnownEnemyHqs()
    {
        foreach (SideId side in _sidesKnowingEnemyHqs)
        {
            if (_teamOfSide[(int)side] is not TeamFog team)
            {
                continue;
            }

            foreach (SideId enemy in MatchFormats.EnemiesOf(_match.Settings.Format, side))
            {
                EntityId hq = _match.StartingHqOf(enemy);
                if (!hq.IsNone && _match.TryGetBuilding(hq, out BuildingState state))
                {
                    team.MutableDiscoveredBuildings[hq] = Remember(state);
                }
            }
        }
    }

    /// <summary>
    /// <paramref name="building"/> went from Side <paramref name="before"/> to another. Whoever knew the building, its old Team above all, knows
    /// whose it is now; its new Team sees with it instead.
    /// </summary>
    internal void NoteNewOwner(BuildingState building, SideId before) => NoteNewTeam(building, _match.TeamOf(before));

    /// <summary>As <see cref="NoteNewOwner"/>, for a building that was on Team <paramref name="before"/>, with the Side it has now or without.</summary>
    internal void NoteNewTeam(BuildingState building, TeamId before)
    {
        foreach (TeamFog team in _teams)
        {
            if (team.Team == _match.TeamOf(building.Side))
            {
                team.MutableDiscoveredBuildings.Remove(building.Id);
            }
            else if (team.Team == before || team.MutableDiscoveredBuildings.ContainsKey(building.Id))
            {
                team.MutableDiscoveredBuildings[building.Id] = Remember(building);
            }
        }
    }

    /// <summary>Has every other Team forget <paramref name="building"/>, which moved, until it sees it again.</summary>
    internal void ForgetWhere(BuildingState building)
    {
        foreach (TeamFog team in _teams)
        {
            if (team.Team != _match.TeamOf(building.Side))
            {
                team.MutableDiscoveredBuildings.Remove(building.Id);
            }
        }
    }

    internal void Walk(IStateWalker walker)
    {
        foreach (TeamFog team in _teams)
        {
            team.Walk(walker, _match.Mode.Tiers != null, _match.DepositsHaveYouth);
        }
    }

    private void RefreshTeam(TeamFog team)
    {
        if (FirstOf(team) is not SideId viewer)
        {
            // All its Sides are Branches of others: nobody sees with it any more.
            return;
        }

        VisibilityState[] cells = team.MutableCells;
        MemoryMarshal.AsBytes(cells.AsSpan()).Replace((byte)VisibilityState.Visible, (byte)VisibilityState.Explored);
        StampBuildingSight(team, cells);
        _sources.Clear();
        AddMovingSources(team.Team, _sources);
        foreach (SightSource source in _sources)
        {
            StampCircle(cells, source);
        }

        using (WhileNothingMoves())
        {
            RememberSeen(team, viewer);
        }
    }

    /// <summary>
    /// Records what the Team sees now of Deposits and enemy buildings, and forgets the buildings it sees gone. It asks only for what
    /// the memory does not hold as it is already: sight could change nothing about the rest, and most of a long match is known.
    /// </summary>
    private void RememberSeen(TeamFog team, SideId viewer)
    {
        // Gathers the sources, which tell where a Deposit could be seen at all.
        TeamSources(viewer);
        team.Stale.Find(_index, _match.SeesWithGuests(viewer), _seenDeposits);
        foreach (DepositState deposit in _seenDeposits)
        {
            // One that somebody told the Team of in the meantime is no news. An empty one was found, or it would not be here.
            if (team.IsStale(deposit))
            {
                if (!SeesPlaceOf(viewer, deposit))
                {
                    continue;
                }

                if (!deposit.IsDepleted && !team.HasDiscoveredDeposit(deposit.Id))
                {
                    _match.NoteFind(viewer, deposit);
                }

                // A found Deposit seen empty is remembered empty, so its memory never shows the old yield again.
                team.NoteDeposit(deposit);
            }

            team.Stale.Set(deposit, _index.TileOf(deposit.Position), isStale: false);
        }

        // A found building gone from the match stays remembered until the Team sees its spot empty.
        SortedDictionary<EntityId, RememberedBuilding> discovered = team.MutableDiscoveredBuildings;
        _forgotten.Clear();
        foreach (KeyValuePair<EntityId, RememberedBuilding> pair in discovered)
        {
            bool alive = _match.TryGetBuilding(pair.Key, out BuildingState building) && building.IsAlive;
            if (!alive && IsVisible(viewer, pair.Value.Position))
            {
                _forgotten.Add(pair.Key);
            }
        }

        foreach (EntityId id in _forgotten)
        {
            discovered.Remove(id);
        }

        foreach (BuildingState building in _match.Buildings)
        {
            if (building.IsAlive && !AreAllies(building.Side, viewer)
                && !(discovered.TryGetValue(building.Id, out RememberedBuilding? remembered) && IsAsRemembered(building, remembered))
                && IsVisibleTo(viewer, building.Id))
            {
                discovered[building.Id] = Remember(building);
            }
        }

        // A clock tower stands out of the Fog wherever it is.
        foreach (BuildingState hq in _match.LandmarkHqs())
        {
            if (!AreAllies(hq.Side, viewer))
            {
                discovered[hq.Id] = Remember(hq);
            }
        }
    }

    /// <summary>Everyone hears that <paramref name="hq"/> has a new Tier: who knew it knows what it looks like now.</summary>
    internal void NoteNewTier(BuildingState hq)
    {
        foreach (TeamFog team in _teams)
        {
            if (team.MutableDiscoveredBuildings.ContainsKey(hq.Id))
            {
                team.MutableDiscoveredBuildings[hq.Id] = Remember(hq);
            }
        }
    }

    /// <summary>Everyone sees that <paramref name="building"/> is gone, wherever it stood.</summary>
    internal void Forget(EntityId building)
    {
        foreach (TeamFog team in _teams)
        {
            team.MutableDiscoveredBuildings.Remove(building);
        }
    }

    private bool IsAsRemembered(BuildingState building, RememberedBuilding remembered) =>
        remembered.Side == building.Side
        && remembered.Definition == building.Definition
        && remembered.Position == building.Position
        && remembered.Yaw == building.Yaw
        && remembered.Footprint == building.Footprint
        && remembered.MaxHp == building.MaxHp
        && remembered.Tier == _match.TierShownAt(building);

    private RememberedBuilding Remember(BuildingState building) =>
        new(building.Side, building.Definition, building.Position, building.Yaw, building.Footprint, building.MaxHp) { Tier = _match.TierShownAt(building) };

    private void AdvanceReveals(TeamFog team, float seconds)
    {
        SortedDictionary<EntityId, float> reveals = team.MutableReveals;
        if (reveals.Count == 0)
        {
            return;
        }

        EntityId[] ids = [.. reveals.Keys];
        foreach (EntityId id in ids)
        {
            float remaining = reveals[id] - seconds;
            if (remaining <= 0f || !IsAlive(id))
            {
                reveals.Remove(id);
            }
            else
            {
                reveals[id] = remaining;
            }
        }
    }

    private bool AreAllies(SideId a, SideId b) => _match.AreAllies(a, b);

    /// <summary>The first Side <paramref name="team"/> started with that is still on it; null when all of them are Branches of others.</summary>
    private SideId? FirstOf(TeamFog team)
    {
        foreach (SideId side in team.Sides)
        {
            if (_match.TeamOf(side) == team.Team)
            {
                return side;
            }
        }

        return null;
    }

    private bool IsAlive(EntityId id)
    {
        if (_match.TryGetUnit(id, out UnitState unit))
        {
            return unit.IsAlive;
        }

        return _match.TryGetBuilding(id, out BuildingState building) && building.IsAlive;
    }

    private bool TryGetSide(EntityId id, out SideId side)
    {
        if (_match.TryGetUnit(id, out UnitState unit) && unit.IsAlive)
        {
            side = unit.Side;
            return true;
        }

        if (_match.TryGetBuilding(id, out BuildingState building) && building.IsAlive)
        {
            side = building.Side;
            return true;
        }

        if (_match.Fleet?.Find(id) is Carts.CartState cart)
        {
            side = cart.Side;
            return true;
        }

        if (_match.FlyingBalloon(id) is Links.GoodsLink balloon)
        {
            side = balloon.Side;
            return true;
        }

        side = default;
        return false;
    }

    private sealed class BuildingSightCache
    {
        public ulong Fingerprint;
        public int[] VisibleCells = [];
    }
}
