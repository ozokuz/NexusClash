using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Fog;

/// <summary>Sight: who sees what from where, and the cells each Team's sight covers.</summary>
public sealed partial class FogOfWar
{
    /// <summary>True when <paramref name="viewer"/>'s Team sees <paramref name="position"/> now.</summary>
    public bool IsVisible(SideId viewer, Vector3 position)
    {
        if (!Enabled)
        {
            return true;
        }

        return AnySourceSees(viewer, position, default);
    }

    /// <summary>As <see cref="IsVisible"/>, for something in the air at <paramref name="position"/>: no wood hides it.</summary>
    private bool IsVisibleAloft(SideId viewer, Vector3 position) => !Enabled || AnySourceSees(viewer, position, default, isAloft: true);

    /// <summary>
    /// True when <paramref name="viewer"/>'s Team sees Unit or building <paramref name="target"/>
    /// now: its own Team's always, an enemy when a timed reveal shows it or a sight source reaches
    /// its edge with nothing uphill in the way.
    /// </summary>
    public bool IsVisibleTo(SideId viewer, EntityId target)
    {
        Vector3 center;
        Vector2 half = default;
        UnitState? body = null;
        if (_match.TryGetUnit(target, out UnitState unit) && unit.IsAlive)
        {
            if (!Enabled || AreAllies(unit.Side, viewer))
            {
                return true;
            }

            if (_match.IsSeenInLight(viewer, unit.Position))
            {
                return true;
            }

            center = unit.Position;
            body = unit;
        }
        else if (_match.Fleet?.Find(target) is Carts.CartState cart)
        {
            return !Enabled || AreAllies(cart.Side, viewer) || _match.IsSeenInLight(viewer, cart.Position) || IsVisible(viewer, cart.Position);
        }
        else if (_match.FlyingBalloon(target) is Links.GoodsLink balloon)
        {
            return !Enabled || AreAllies(balloon.Side, viewer) || IsVisibleAloft(viewer, _match.PlaceOf(balloon));
        }
        else if (_match.TryGetBuilding(target, out BuildingState building) && building.IsAlive)
        {
            if (!Enabled || AreAllies(building.Side, viewer))
            {
                return true;
            }

            if (_match.IsLampLit(building))
            {
                return true;
            }

            center = building.Position;
            half = building.Footprint * 0.5f;
        }
        else
        {
            return false;
        }

        if (viewer != SideId.Neutral && TeamOf(viewer).Reveals.TryGetValue(target, out float remaining) && remaining > 0f)
        {
            return true;
        }

        return AnySourceSees(viewer, center, half, body, body?.IsAloft == true, looksBack: true);
    }

    /// <summary>
    /// True when woods or rock fields hide <paramref name="shooter"/>, which fires at something of <paramref name="viewer"/> at <paramref name="target"/>: nobody on that Team sees it, whatever a
    /// timed reveal shows, and either somebody would without them or they stand between it and its target.
    /// </summary>
    internal bool IsHiddenByFill(SideId viewer, EntityId shooter, Vector3 target)
    {
        if (!Enabled || _fills == null || viewer == SideId.Neutral)
        {
            return false;
        }

        UnitState? body = _match.TryGetUnit(shooter, out UnitState unit) ? unit : null;
        BuildingState? building = body == null && _match.TryGetBuilding(shooter, out BuildingState found) ? found : null;
        if ((body == null && building == null) || body?.IsAloft == true)
        {
            return false;
        }

        Vector3 center = body?.Position ?? building!.Position;
        Vector2 half = building == null ? default : building.Footprint * 0.5f;
        if (AnySourceSees(viewer, center, half, body, looksBack: true))
        {
            return false;
        }

        Vector3 edge = body?.ClosestEdgePoint(target) ?? ClampToRect(target, center, half);
        return AnySourceSees(viewer, center, half, body, isAloft: true)
            || IsBehindFill(new SightSource(target, SimMath.Length((center - target) with { Y = 0f })), center, edge, looksBack: true);
    }

    /// <summary>True when <paramref name="unit"/> itself has <paramref name="building"/> in sight, whoever else sees it, with Fog of war or without.</summary>
    internal bool IsInSightOf(UnitState unit, BuildingState building) => Sees(SourceOf(unit), building.Position, building.Footprint * 0.5f, body: null, isAloft: false, looksBack: true);

    /// <summary>True when <paramref name="viewer"/>'s Team sees Deposit <paramref name="deposit"/> now (any part of its footprint).</summary>
    public bool IsDepositVisible(SideId viewer, EntityId deposit)
    {
        if (!_match.TryGetDeposit(deposit, out DepositState state) || state.IsDepleted)
        {
            return false;
        }

        return !Enabled || SeesPlaceOf(viewer, state);
    }

    /// <summary>
    /// True when <paramref name="viewer"/>'s Team sees that <paramref name="deposit"/> stands, or that its place is empty. A piece of a fill that hides what is behind
    /// it is seen when the last <see cref="Refresh"/> showed any of its ground: then whatever hides something from a Team is known to it.
    /// </summary>
    internal bool SeesPlaceOf(SideId viewer, DepositState deposit)
    {
        if (Enabled && _fills != null && viewer != SideId.Neutral && deposit.Fill is { BlocksSight: true } fill)
        {
            return _fills.IsAnySeen(TeamOf(viewer).MutableCells, deposit.Position, fill) || _match.IsSeenByGuests(viewer, deposit.Position);
        }

        return deposit.IsDepleted ? IsVisible(viewer, deposit.Position) : !Enabled || AnySourceSees(viewer, deposit.Position, deposit.Footprint * 0.5f);
    }

    /// <summary>
    /// True when <paramref name="attacker"/> may target Unit or building <paramref name="target"/>:
    /// an enemy it sees, or an enemy starting HQ when its Side knows where those are.
    /// </summary>
    public bool CanTarget(SideId attacker, EntityId target)
    {
        if (!TryGetSide(target, out SideId targetSide) || AreAllies(targetSide, attacker))
        {
            return false;
        }

        if (IsVisibleTo(attacker, target))
        {
            return true;
        }

        return KnowsEnemyHqs(attacker) && _match.StartingHqOf(targetSide) == target;
    }

    /// <summary>True when <paramref name="viewer"/>'s Team sees the footprint's centre and its four corners, a little inside.</summary>
    public bool IsFootprintVisible(SideId viewer, Vector3 center, float halfX, float halfZ)
    {
        if (!Enabled)
        {
            return true;
        }

        float insetX = SimMath.Max(0.1f, halfX - 0.15f);
        float insetZ = SimMath.Max(0.1f, halfZ - 0.15f);
        return IsVisible(viewer, center)
            && IsVisible(viewer, center + new Vector3(insetX, 0f, insetZ))
            && IsVisible(viewer, center + new Vector3(-insetX, 0f, insetZ))
            && IsVisible(viewer, center + new Vector3(insetX, 0f, -insetZ))
            && IsVisible(viewer, center + new Vector3(-insetX, 0f, -insetZ));
    }

    /// <summary>
    /// True when <paramref name="viewer"/>'s Team knows of building <paramref name="building"/>, as its
    /// MatchView shows it: its own Team's live buildings, enemy ones it sees now, and enemy ones it
    /// remembers, even one destroyed since out of its sight (until it sees the spot empty).
    /// </summary>
    public bool HasDiscovered(SideId viewer, EntityId building)
    {
        if (!_match.TryGetBuilding(building, out BuildingState state) || !state.IsAlive)
        {
            return Enabled && TeamOf(viewer).HasDiscoveredBuilding(building);
        }

        return AreAllies(state.Side, viewer) || TeamOf(viewer).HasDiscoveredBuilding(building) || IsVisibleTo(viewer, building);
    }

    /// <summary>True when <paramref name="viewer"/>'s Team sees the edge of <paramref name="body"/>, or without one of the rectangle <paramref name="half"/> to each side of <paramref name="center"/>.</summary>
    /// <param name="isAloft">True for something no wood hides.</param>
    /// <param name="looksBack">True for a Unit or building, false for a place (<see cref="IsBehindFill"/>).</param>
    private bool AnySourceSees(SideId viewer, Vector3 center, Vector2 half, UnitState? body = null, bool isAloft = false, bool looksBack = false)
    {
        if (_match.IsSeenByGuests(viewer, center))
        {
            return true;
        }

        List<SightSource> sources = TeamSources(viewer);
        if (_gatheredTeam == null)
        {
            foreach (SightSource source in sources)
            {
                if (Sees(source, center, half, body, isAloft, looksBack))
                {
                    return true;
                }
            }

            return false;
        }

        _index.Find(center, body == null ? half : new Vector2(body.CollisionRadius), _nearSources);
        foreach (int near in _nearSources)
        {
            if (Sees(sources[near], center, half, body, isAloft, looksBack))
            {
                return true;
            }
        }

        return false;
    }

    private bool Sees(SightSource source, Vector3 center, Vector2 half, UnitState? body, bool isAloft, bool looksBack)
    {
        Vector3 edge = body?.ClosestEdgePoint(source.Position) ?? ClampToRect(source.Position, center, half);
        return WithinRange(source, edge, source.Range) && HasLineOfSight(source, center) && (isAloft || !IsBehindFill(source, center, edge, looksBack));
    }

    /// <summary>
    /// Until the result is disposed, what a Team sees with is gathered once for all sight questions about it in a row. Nothing may
    /// move, appear or die before then. Within another such scope it changes nothing.
    /// </summary>
    internal StillScope WhileNothingMoves()
    {
        bool wasStill = _isStill;
        _isStill = true;
        return new StillScope(this, wasStill);
    }

    internal readonly ref struct StillScope(FogOfWar fog, bool wasStill)
    {
        public void Dispose()
        {
            if (!wasStill)
            {
                fog._isStill = false;
                fog._gatheredTeam = null;
            }
        }
    }

    /// <summary>The live sight sources of <paramref name="viewer"/>'s Team, or of all that is neutral, which has no memory of its own: Units and what its Heroes sent out, then buildings.</summary>
    private List<SightSource> TeamSources(SideId viewer)
    {
        TeamFog? team = viewer == SideId.Neutral ? null : TeamOf(viewer);
        if (team != null && team == _gatheredTeam)
        {
            return _sources;
        }

        TeamId side = team?.Team ?? TeamId.Neutral;
        _gatheredTeam = _isStill ? team : null;
        _sources.Clear();
        AddMovingSources(side, _sources);
        foreach (BuildingState building in _match.Buildings)
        {
            if (building.IsAlive && _match.TeamOf(building.Side) == side)
            {
                _sources.Add(SourceOf(building));
            }
        }

        if (_gatheredTeam != null)
        {
            _index.Fill(_sources, SightSlack);
        }

        return _sources;
    }

    private void AddMovingSources(TeamId team, List<SightSource> sources)
    {
        foreach (UnitState unit in _match.Units)
        {
            if (unit.IsAlive && _match.TeamOf(unit.Side) == team)
            {
                sources.Add(SourceOf(unit));
            }
        }

        foreach (AbilityArea area in _match.AbilityAreas)
        {
            if (_match.TeamOf(area.Side) == team && _match.Definitions.GetAbility(area.Ability).Effect is DamageStorm { SightRange: > 0f } storm)
            {
                sources.Add(new SightSource(area.Position, storm.SightRange));
            }
        }
    }

    private float SightRangeOf(UnitState unit)
    {
        float range = _match.Definitions.GetUnit(unit.Definition).SightRange * _match.SightPercentNow / 100f;
        return unit.Conditions.SightLimit is float limit ? SimMath.Min(range, limit) : range;
    }

    private float SightRangeOf(BuildingState building) => building.IsUnderConstruction
        ? _match.Definitions.Rules.ConstructionSiteSightRange * _match.SightPercentNow / 100f
        : _match.WatchRangeOf(building) ?? (_match.Definitions.GetBuilding(building.Definition).SightRange * _match.SightPercentNow / 100f);

    private int LevelsUpOf(BuildingState building) =>
        _match.WatchRangeOf(building) == null ? 0 : _match.Definitions.GetBuilding(building.Definition).Watch!.LevelsUp;

    private SightSource SourceOf(UnitState unit) => new(unit.Position, SightRangeOf(unit), IsAloft: unit.IsAloft) { Radius = unit.CollisionRadius };

    private SightSource SourceOf(BuildingState building) => new(building.Position, SightRangeOf(building), LevelsUpOf(building));

    /// <summary>True when <paramref name="building"/> itself has <paramref name="unit"/> in sight, whoever else sees it, with Fog of war or without.</summary>
    internal bool IsInSightOf(BuildingState building, UnitState unit) => Sees(SourceOf(building), unit.Position, default, unit, unit.IsAloft, looksBack: true);

    private bool HasLineOfSight(SightSource source, Vector3 target)
    {
        MapTerrain? terrain = _match.Map?.Terrain;
        Vector3 eyes = source.Position;
        return (terrain == null || !terrain.CrossesCliffUpward(eyes, terrain.HeightAt(eyes) + (source.LevelsUp * MapTerrain.LevelHeight), target)) && !IsBehindCover(eyes, target);
    }

    /// <summary>
    /// True when woods or rock fields hide both the middle of something and the <paramref name="edge"/> nearest to the eyes: a large building shows as soon as either does.
    /// Lines between the same two cells can fall on others one way than the other way round. So with <paramref name="looksBack"/> it counts too who would be seen from there at the height of
    /// these eyes, and two that see equally far see each other or neither does. The fog as it is drawn leaves that out: such a one shows at the edge of the dark.
    /// </summary>
    private bool IsBehindFill(SightSource source, Vector3 center, Vector3 edge, bool looksBack)
    {
        if (_fills == null || source.IsAloft)
        {
            return false;
        }

        FillShade shade = ShadeFrom(source);
        if (!IsHidden(shade, edge) || !IsHidden(shade, center))
        {
            return false;
        }

        if (!looksBack)
        {
            return true;
        }

        FillShade back = _fills.From(center, source.Range, _fills.LevelAt(source.Position) + source.LevelsUp - _fills.LevelAt(center));
        return IsHidden(back, source.Position) && (source.Radius <= 0f || IsHidden(back, UnitState.EdgeTowards(source.Position, source.Radius, center)));
    }

    private bool IsHidden(FillShade shade, Vector3 place)
    {
        (int x, int z) = _fills!.CellOf(place);
        return shade.Hides(x, z);
    }

    private FillShade ShadeFrom(SightSource source)
    {
        if (_fills == null || source.IsAloft)
        {
            return default;
        }

        TakeChangedDeposits();
        return _fills.From(source.Position, source.Range, source.LevelsUp);
    }

    /// <summary>True when the Cover of a Glade stands between them. No height helps: it is closed from above as well.</summary>
    private bool IsBehindCover(Vector3 eyes, Vector3 target)
    {
        List<Glades.CoverScreen> screens = _match.CoverScreens;
        for (int i = 0; i < screens.Count; i++)
        {
            if (screens[i].Blocks(eyes, target))
            {
                return true;
            }
        }

        return false;
    }

    private static bool WithinRange(SightSource source, Vector3 point, float range)
    {
        float dx = source.Position.X - point.X;
        float dz = source.Position.Z - point.Z;
        float r = range + SightSlack;
        return dx * dx + dz * dz <= r * r;
    }

    private static Vector3 ClampToRect(Vector3 from, Vector3 center, Vector2 half) => new(
        SimMath.Clamp(from.X, center.X - half.X, center.X + half.X),
        center.Y,
        SimMath.Clamp(from.Z, center.Z - half.Y, center.Z + half.Y));

    /// <summary>Stamps the Team's building sight, worked out again only when one of its buildings or their sight changed.</summary>
    private void StampBuildingSight(TeamFog team, VisibilityState[] cells)
    {
        ulong fingerprint = 14695981039346656037UL + (ulong)_match.CoverVersion;
        const ulong prime = 1099511628211UL;
        foreach (BuildingState building in _match.Buildings)
        {
            if (!building.IsAlive || _match.TeamOf(building.Side) != team.Team)
            {
                continue;
            }

            fingerprint = (fingerprint ^ (uint)building.Id.Value) * prime;
            fingerprint = (fingerprint ^ (uint)BitConverter.SingleToInt32Bits(SightRangeOf(building))) * prime;
            fingerprint = (fingerprint ^ (uint)LevelsUpOf(building)) * prime;
            fingerprint = (fingerprint ^ (uint)BitConverter.SingleToInt32Bits(building.Position.X)) * prime;
            fingerprint = (fingerprint ^ (uint)BitConverter.SingleToInt32Bits(building.Position.Z)) * prime;
            if (_fills != null)
            {
                fingerprint = (fingerprint ^ (uint)ShadeFrom(SourceOf(building)).Number) * prime;
            }
        }

        if (!_buildingSight.TryGetValue(team.Team, out BuildingSightCache? cache))
        {
            cache = new BuildingSightCache { Fingerprint = ~fingerprint };
            _buildingSight[team.Team] = cache;
        }

        if (cache.Fingerprint != fingerprint)
        {
            cache.VisibleCells = CellsSeenByBuildings(team, cells.Length);
            cache.Fingerprint = fingerprint;
        }

        MarkVisible(cells, cache.VisibleCells);
    }

    /// <summary>The loop over so many cells has a method of its own: .NET compiles one that runs long anew while it runs, and the tick waits longer the more there is around it.</summary>
    private static void MarkVisible(VisibilityState[] cells, int[] visible)
    {
        foreach (int index in visible)
        {
            cells[index] = VisibilityState.Visible;
        }
    }

    private int[] CellsSeenByBuildings(TeamFog team, int cellCount)
    {
        if (_scratch == null || _scratch.Length != cellCount)
        {
            _scratch = new VisibilityState[cellCount];
        }
        else
        {
            Array.Clear(_scratch);
        }

        foreach (BuildingState building in _match.Buildings)
        {
            if (building.IsAlive && _match.TeamOf(building.Side) == team.Team)
            {
                StampCircle(_scratch, SourceOf(building));
            }
        }

        List<int> visible = new();
        for (int i = 0; i < _scratch.Length; i++)
        {
            if (_scratch[i] == VisibilityState.Visible)
            {
                visible.Add(i);
            }
        }

        return [.. visible];
    }

    private void StampCircle(VisibilityState[] grid, SightSource source) =>
        SightStamp.StampCircle(grid, Width, Height, Origin, _match.Map?.Terrain, source.Position, source.Range, source.LevelsUp, _match.CoverScreens, ShadeFrom(source));
}
