using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Cover;

/// <summary>
/// Cover by area: sources cover cells, and rules ask whether a place is covered. It knows kinds of cover only by their id, and sources only by
/// who they are and what <see cref="CoverRecord"/> they have, so the lee of a tree, the air of a post, the warmth of a stove and shade are all one thing here.
/// <para>
/// It is no state: whoever has the sources (the match, or a viewer from its view) goes through all of them with <see cref="Begin"/>,
/// <see cref="Put"/> and <see cref="End"/>. That is cheap, because only a source that came, went, moved, turned, was switched or changed hands has
/// its cells worked out again.
/// </para>
/// <para>
/// Of sources that never move, and are too many to go through each time, it is told only when one comes or goes (<see cref="Stand"/>, <see cref="Leave"/>).
/// </para>
/// </summary>
public sealed class CoverMap
{
    /// <summary>What the shares of its sources have to add up to for a place to be covered, in percent.</summary>
    public const int Full = 100;

    /// <summary>The audience of cover that is for everybody.</summary>
    private const int Everybody = int.MinValue;

    private readonly record struct Key(EntityId Source, int Part);

    /// <summary>What a source was when its cells were worked out. As long as it is equal they still hold.</summary>
    private readonly record struct Cast(int Kind, int Audience, int Share, CoverArea Area);

    private readonly record struct Standing(ValueList<CoverRecord> Covers, Vector3 Center, Vector2 Size, TeamId Team);

    private sealed class Entry
    {
        public required Cast Cast { get; init; }
        public required List<int> Cells { get; init; }
        public int Round { get; set; }
    }

    private readonly CoverGrid _grid;
    private readonly ValueList<CoverKindRecord> _kinds;
    private readonly Dictionary<Key, Entry> _entries = [];
    private readonly Dictionary<(int Kind, int Audience), int[]> _layers = [];
    private readonly List<Key> _gone = [];

    /// <summary>What <see cref="Stand"/> was told, to lay it anew when the wind turns, and what became of it.</summary>
    private readonly Dictionary<EntityId, Standing> _standing = [];
    private readonly Dictionary<Key, Entry> _standingEntries = [];
    private int _round;
    private int _mostParts;
    private float? _stormYaw;

    /// <param name="mapSize">The size of the Map in metres, X by Z.</param>
    /// <param name="terrain">Its ground; null for a flat field.</param>
    /// <param name="kinds">The kinds of cover its world has. Sources of any other are ignored.</param>
    public CoverMap(Vector2 mapSize, MapTerrain? terrain, ValueList<CoverKindRecord> kinds)
    {
        _grid = new CoverGrid(mapSize, terrain);
        _kinds = kinds;
    }

    /// <summary>Goes up whenever the cover of any cell changed.</summary>
    public int Version { get; private set; }

    /// <summary>How many cells were worked out for sources that changed, since the start: what it cost.</summary>
    public long CellsCast { get; private set; }

    public int CellsX => _grid.CellsX;
    public int CellsZ => _grid.CellsZ;

    /// <summary>Starts going through the sources, with the wind of the Storm to come; null when it isn't known, and then nothing gives cover from it.</summary>
    public void Begin(float? stormYaw)
    {
        _round++;
        if (_stormYaw != stormYaw)
        {
            _stormYaw = stormYaw;
            foreach ((EntityId source, Standing standing) in _standing)
            {
                LayStanding(source, standing);
            }
        }

        for (int kind = 0; kind < _kinds.Count; kind++)
        {
            if (_kinds[kind].GroundReach > 0f && YawOf(_kinds[kind]) is float yaw)
            {
                // The ground counts as one source that never moves; only its direction and its reach can change.
                CoverArea area = new(CoverShape.Behind, Vector3.Zero, Vector2.Zero, _kinds[kind].GroundReach, 0f, yaw, 0);
                Lay(new Key(EntityId.None, kind), new Cast(kind, Everybody, Full, area), _entries, isGround: true);
            }
        }
    }

    /// <summary>Says that <paramref name="source"/> stands at <paramref name="center"/> and gives <paramref name="covers"/>.</summary>
    /// <param name="size">Its footprint in metres.</param>
    /// <param name="team">Whose it is, for cover that is only for its Team.</param>
    /// <param name="isWorking">False when what needs work gives no cover now.</param>
    public void Put(EntityId source, ValueList<CoverRecord> covers, Vector3 center, Vector2 size, TeamId team, bool isWorking = true)
    {
        System.ArgumentNullException.ThrowIfNull(covers);
        _mostParts = SimMath.Max(_mostParts, covers.Count);
        for (int part = 0; part < covers.Count; part++)
        {
            CoverRecord cover = covers[part];
            if ((isWorking || !cover.NeedsWork) && KindOf(cover.Kind) is >= 0 and int kind && AreaOf(cover, center, size) is CoverArea area)
            {
                Lay(new Key(source, part), new Cast(kind, cover.IsForTeam ? team.Index : Everybody, cover.Share, area), _entries);
            }
        }
    }

    /// <summary>Says that <paramref name="source"/>, which <see cref="Put"/> doesn't name, stands at <paramref name="center"/> and gives <paramref name="covers"/> until <see cref="Leave"/>. Saying it again changes nothing.</summary>
    /// <param name="size">Its footprint in metres.</param>
    /// <param name="team">Whose it is, for cover that is only for its Team.</param>
    public void Stand(EntityId source, ValueList<CoverRecord> covers, Vector3 center, Vector2 size, TeamId team)
    {
        System.ArgumentNullException.ThrowIfNull(covers);
        Standing standing = new(covers, center, size, team);
        if (_standing.TryGetValue(source, out Standing known))
        {
            if (known == standing)
            {
                return;
            }

            Leave(source);
        }

        _mostParts = SimMath.Max(_mostParts, covers.Count);
        _standing.Add(source, standing);
        LayStanding(source, standing);
    }

    /// <summary>Says that <paramref name="source"/> stands there no more. It may be one that never did.</summary>
    public void Leave(EntityId source)
    {
        if (_standing.Remove(source, out Standing standing))
        {
            for (int part = 0; part < standing.Covers.Count; part++)
            {
                LiftStanding(new Key(source, part));
            }
        }
    }

    /// <summary>Says that nothing of what <see cref="Stand"/> named stands there any more.</summary>
    public void LeaveAll()
    {
        foreach (Entry entry in _standingEntries.Values)
        {
            Lift(entry);
        }

        _standingEntries.Clear();
        _standing.Clear();
    }

    /// <summary>Ends going through the sources: those that weren't named are gone.</summary>
    public void End()
    {
        foreach ((Key key, Entry entry) in _entries)
        {
            if (entry.Round != _round)
            {
                _gone.Add(key);
            }
        }

        foreach (Key key in _gone)
        {
            Lift(_entries[key]);
            _entries.Remove(key);
        }

        _gone.Clear();
    }

    /// <summary>True when somebody of <paramref name="team"/> at <paramref name="place"/> has cover of <paramref name="kind"/>.</summary>
    public bool IsCovered(DefinitionId kind, Vector3 place, TeamId team)
    {
        (int x, int z) = _grid.CellAt(place);
        return _grid.Holds(x, z) && ShareAt(kind, _grid.Index(x, z), team) >= Full;
    }

    /// <summary>True when at least half of a footprint has cover of <paramref name="kind"/>: enough for the building on it.</summary>
    public bool IsCovered(DefinitionId kind, Vector3 center, Vector2 size, TeamId team) => IsCovered(kind, center, size, team, without: EntityId.None);

    /// <summary>True when that footprint would lose its cover of <paramref name="kind"/> if <paramref name="source"/> were gone.</summary>
    public bool DependsOn(EntityId source, DefinitionId kind, Vector3 center, Vector2 size, TeamId team) =>
        IsCovered(kind, center, size, team) && !IsCovered(kind, center, size, team, source);

    /// <summary>True when <paramref name="source"/> gives any of the cover of <paramref name="kind"/> that footprint has, needed or not.</summary>
    public bool Helps(EntityId source, DefinitionId kind, Vector3 center, Vector2 size, TeamId team)
    {
        // Most sources are too far off, and looking through their cells takes long.
        if (!IsNear(source, center, size))
        {
            return false;
        }

        (int fromX, int fromZ, int toX, int toZ) = SpanUnder(center, size);
        for (int z = SimMath.Max(0, fromZ); z <= SimMath.Min(CellsZ - 1, toZ); z++)
        {
            for (int x = SimMath.Max(0, fromX); x <= SimMath.Min(CellsX - 1, toX); x++)
            {
                if (GivenBy(source, kind, _grid.Index(x, z), team) > 0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>How much cover of <paramref name="kind"/> cell number <paramref name="cell"/> has for <paramref name="team"/>, in percent of what it needs. Cells are counted along X, then Z.</summary>
    public int ShareAt(DefinitionId kind, int cell, TeamId team)
    {
        int index = KindOf(kind);
        return index < 0 ? 0 : In(index, Everybody, cell) + In(index, team.Index, cell);
    }

    /// <summary>The cells a source with <paramref name="covers"/> would give a share of cover of <paramref name="kind"/> at <paramref name="center"/>: what a preview shows. In no order.</summary>
    public IReadOnlyCollection<int> CellsOf(DefinitionId kind, ValueList<CoverRecord> covers, Vector3 center, Vector2 size)
    {
        System.ArgumentNullException.ThrowIfNull(covers);
        HashSet<int> cells = [];
        foreach (CoverRecord cover in covers)
        {
            if (cover.Kind == kind && AreaOf(cover, center, size) is CoverArea area)
            {
                cells.UnionWith(area.CellsOn(_grid));
            }
        }

        return cells;
    }

    /// <summary>The middle of cell number <paramref name="cell"/>, at height 0.</summary>
    public Vector3 CenterOf(int cell) => _grid.CenterOf(cell % CellsX, cell / CellsX);

    /// <summary>The cells of the Map under a footprint.</summary>
    internal IEnumerable<int> CellsUnder(Vector3 center, Vector2 size)
    {
        (int fromX, int fromZ, int toX, int toZ) = SpanUnder(center, size);
        for (int z = SimMath.Max(0, fromZ); z <= SimMath.Min(CellsZ - 1, toZ); z++)
        {
            for (int x = SimMath.Max(0, fromX); x <= SimMath.Min(CellsX - 1, toX); x++)
            {
                yield return _grid.Index(x, z);
            }
        }
    }

    private bool IsCovered(DefinitionId kind, Vector3 center, Vector2 size, TeamId team, EntityId without)
    {
        if (KindOf(kind) < 0)
        {
            return false;
        }

        (int fromX, int fromZ, int toX, int toZ) = SpanUnder(center, size);
        int covered = 0;
        int all = 0;
        for (int z = fromZ; z <= toZ; z++)
        {
            for (int x = fromX; x <= toX; x++)
            {
                all++;
                int cell = _grid.Holds(x, z) ? _grid.Index(x, z) : -1;
                covered += cell >= 0 && ShareAt(kind, cell, team) - (without.IsNone ? 0 : GivenBy(without, kind, cell, team)) >= Full ? 1 : 0;
            }
        }

        return covered * 2 >= all;
    }

    private (int FromX, int FromZ, int ToX, int ToZ) SpanUnder(Vector3 center, Vector2 size)
    {
        Vector3 reach = new((size.X * 0.5f) - 0.5f, 0f, (size.Y * 0.5f) - 0.5f);
        (int fromX, int fromZ) = _grid.CellAt(center - reach);
        (int toX, int toZ) = _grid.CellAt(center + reach);
        return (fromX, fromZ, toX, toZ);
    }

    /// <summary>False when no cell of <paramref name="source"/> can lie under that footprint.</summary>
    private bool IsNear(EntityId source, Vector3 center, Vector2 size)
    {
        for (int part = 0; part < _mostParts; part++)
        {
            if (Find(new Key(source, part)) is Entry entry)
            {
                CoverArea area = entry.Cast.Area;
                float most = area.Reach + area.Spread + area.Size.X + area.Size.Y + size.X + size.Y;
                if (SimMath.Abs(area.Center.X - center.X) <= most && SimMath.Abs(area.Center.Z - center.Z) <= most)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private int GivenBy(EntityId source, DefinitionId kind, int cell, TeamId team)
    {
        int share = 0;
        for (int part = 0; part < _mostParts; part++)
        {
            if (Find(new Key(source, part)) is not Entry entry)
            {
                continue;
            }

            Cast cast = entry.Cast;
            share += _kinds[cast.Kind].Id == kind && (cast.Audience == Everybody || cast.Audience == team.Index) && entry.Cells.Contains(cell) ? cast.Share : 0;
        }

        return share;
    }

    private Entry? Find(Key key) => _entries.GetValueOrDefault(key) ?? _standingEntries.GetValueOrDefault(key);

    private void LayStanding(EntityId source, Standing standing)
    {
        for (int part = 0; part < standing.Covers.Count; part++)
        {
            CoverRecord cover = standing.Covers[part];
            Key key = new(source, part);
            if (KindOf(cover.Kind) is >= 0 and int kind && AreaOf(cover, standing.Center, standing.Size) is CoverArea area)
            {
                Lay(key, new Cast(kind, cover.IsForTeam ? standing.Team.Index : Everybody, cover.Share, area), _standingEntries);
            }
            else
            {
                LiftStanding(key);
            }
        }
    }

    private void LiftStanding(Key key)
    {
        if (_standingEntries.Remove(key, out Entry? entry))
        {
            Lift(entry);
        }
    }

    private void Lay(Key key, Cast cast, Dictionary<Key, Entry> entries, bool isGround = false)
    {
        if (entries.TryGetValue(key, out Entry? known))
        {
            if (known.Cast == cast)
            {
                known.Round = _round;
                return;
            }

            Lift(known);
        }

        List<int> cells = isGround ? CoverArea.BehindHighGround(_grid, cast.Area.Yaw, cast.Area.Reach) : cast.Area.CellsOn(_grid);
        Entry entry = new() { Cast = cast, Cells = cells, Round = _round };
        entries[key] = entry;
        Add(entry, 1);
    }

    private void Lift(Entry entry) => Add(entry, -1);

    private void Add(Entry entry, int sign)
    {
        if (!_layers.TryGetValue((entry.Cast.Kind, entry.Cast.Audience), out int[]? layer))
        {
            layer = new int[CellsX * CellsZ];
            _layers.Add((entry.Cast.Kind, entry.Cast.Audience), layer);
        }

        foreach (int cell in entry.Cells)
        {
            layer[cell] += sign * entry.Cast.Share;
        }

        CellsCast += entry.Cells.Count;
        Version++;
    }

    private int In(int kind, int audience, int cell) => _layers.TryGetValue((kind, audience), out int[]? layer) ? layer[cell] : 0;

    private CoverArea? AreaOf(CoverRecord cover, Vector3 center, Vector2 size)
    {
        int kind = KindOf(cover.Kind);
        float? yaw = kind < 0 ? null : cover.Shape == CoverShape.Behind ? YawOf(_kinds[kind]) : 0f;
        return yaw is float falls ? new CoverArea(cover.Shape, center with { Y = 0f }, size, cover.Reach, cover.Spread, falls, _grid.LevelAt(center)) : null;
    }

    private float? YawOf(CoverKindRecord kind) => kind.Direction == CoverDirection.StormWind ? _stormYaw : kind.Yaw;

    private int KindOf(DefinitionId id)
    {
        for (int i = 0; i < _kinds.Count; i++)
        {
            if (_kinds[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }
}
