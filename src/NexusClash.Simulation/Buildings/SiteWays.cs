using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Buildings;

/// <summary>
/// The way to a site on pieces of a fill: what Workers have to fell before they get to it, if anything. The one rule for the match, its preview and that of a LAN Guest.
/// It goes only by what a Side knows, so its answers tell nobody of a piece they haven't found: those it knows to stand are in the way, and the buildings of its Team, but not
/// ground it never saw. What it worked out it keeps until one of these is another, so that asking for one place after another, as under a cursor, costs next to nothing.
/// </summary>
public sealed class SiteWays
{
    /// <summary>How far beside a piece somebody who clears it stands at most. Whatever stands on the Build grid has a corner of a cell right at its edge.</summary>
    private const float BesidePiece = BuildGrid.CellSize * 0.5f;

    /// <summary>From a Unit to a corner of the cell it stands in, and from one right against something to the next that is open.</summary>
    private const float BesideUnit = BuildGrid.CellSize * 0.75f;

    private readonly List<Piece> _pieces = [];
    private readonly List<OwnBuilding> _buildings = [];
    private readonly List<NavFootprint> _barriers = [];
    private readonly List<NavFootprint> _others = [];
    private readonly List<EntityId> _shared = [];
    private readonly HashSet<EntityId> _sharedPieces = [];
    private readonly List<int> _inTheWay = [];
    private readonly List<int> _beside = [];
    private readonly List<int> _from = [];

    /// <summary>The costs of cutting from the HQs, and from where somebody stands who can't get to them. Each holds until the ground or its start is another, so those who are sent have their own.</summary>
    private readonly CutWays _fromHqs = new();
    private readonly CutWays _fromUnits = new();
    private readonly CutWays _fromHqsOfSent = new();
    private readonly CutWays _fromSent = new();
    private float _padding;
    private float _metersPerSecond;
    private MapTerrain? _terrain;

    /// <summary>The corners of the way that was asked for last; null when it is open.</summary>
    private List<int>? _lastWay;
    private KnownGround? _ground;
    private (MatchView View, SideId Side)? _seen;
    private (GeneratedMap? Map, ValueList<int> Gone)? _map;

    /// <summary>A piece of a fill that stands as far as the Side knows.</summary>
    internal readonly record struct Piece(EntityId Id, NavFootprint Ground, float SecondsToClear);

    /// <summary>A building of the Team, which stands in the way unless its own ground has to be cleared first.</summary>
    internal readonly record struct OwnBuilding(NavFootprint Ground, bool IsUnderConstruction);

    /// <summary>What a Side knows of the ground.</summary>
    /// <param name="Pieces">The pieces it knows to stand; null when they are the same as before.</param>
    /// <param name="Buildings">All buildings of its Team that Units walk around.</param>
    /// <param name="Barriers">What else nobody walks over or takes away: the Covers of Glades, a closed Ramp and the Exchange.</param>
    /// <param name="Others">The buildings of others that it knows. Fighters can remove them, so they close no open way, but none is cut through them.</param>
    /// <param name="Shared">The pieces on the ways to sites of its Team. They fall anyway, so a way over them costs no more than walking.</param>
    internal readonly record struct Known(
        MapTerrain Terrain, IEnumerable<Piece>? Pieces, IEnumerable<OwnBuilding> Buildings, IEnumerable<NavFootprint> Barriers, IEnumerable<NavFootprint> Others, IEnumerable<EntityId> Shared);

    private sealed class CutWays
    {
        public List<NavFootprint> Starts { get; } = [];
        public GroundDistanceField? Field { get; set; }
    }

    /// <summary>Takes in what a Side knows now, and works the ground out anew only when that is something else.</summary>
    internal void Look(Known known, MatchRulesRecord rules)
    {
        (_padding, _metersPerSecond) = (rules.PlacementDepositClearancePadding, rules.ClearingMetersPerSecond);
        if (!Take(_shared, known.Shared))
        {
            _sharedPieces.Clear();
            _sharedPieces.UnionWith(_shared);
            ForgetCuts();
        }

        bool isSame = Take(_buildings, known.Buildings) & (known.Pieces == null || Take(_pieces, known.Pieces)) & Take(_barriers, known.Barriers) & Take(_others, known.Others)
            & ReferenceEquals(known.Terrain, _terrain);
        if (isSame && _ground != null)
        {
            return;
        }

        if (_ground == null || !ReferenceEquals(known.Terrain, _terrain))
        {
            (_terrain, _ground) = (known.Terrain, new KnownGround(known.Terrain));
        }

        ForgetCuts();
        ILookup<bool, NavFootprint> buildings = _buildings.ToLookup(
            building => building.IsUnderConstruction && _pieces.Exists(piece => Match.IsInWayOf(building.Ground, piece.Ground.Center, piece.Ground.Size, _padding)), building => building.Ground);
        _ground.Lay(_pieces.Select(piece => piece.Ground), buildings[false].Concat(_barriers), spared: buildings[true].Concat(_others));
    }

    private void ForgetCuts() => (_fromHqs.Field, _fromUnits.Field, _fromHqsOfSent.Field, _fromSent.Field) = (null, null, null, null);

    /// <summary>The same from what <paramref name="side"/> sees in <paramref name="view"/>. Asked again with the same view, it looks at nothing.</summary>
    /// <param name="settings">With the Map the match began on.</param>
    internal void Look(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, SideId side)
    {
        if (_seen is { } seen && ReferenceEquals(seen.View, view) && seen.Side == side)
        {
            return;
        }

        _seen = (view, side);
        MapTerrain? terrain = _terrain;
        if (terrain == null || _map is not { } map || !ReferenceEquals(map.Map, settings.Map) || map.Gone != view.GoneRocks)
        {
            _map = (settings.Map, view.GoneRocks);
            terrain = settings.Without(view.GoneRocks).Map?.Terrain ?? FlatFor(BuildGrid.For(settings));
        }

        TeamId? team = view.SideOf(side)?.Team;
        EnvironmentRecord world = definitions.WorldOf(settings);
        bool IsOfTeam(BuildingView building) => view.SideOf(building.Side)?.Team is TeamId other && other == team;
        IEnumerable<BuildingView> solid = view.Buildings.Where(building => !Match.IsRoof(definitions.GetBuilding(building.Definition)));
        Look(
            new Known(
                terrain,
                view.Deposits.Where(deposit => deposit.Fill != null && !deposit.IsDepleted)
                    .Select(deposit => new Piece(deposit.Id, new NavFootprint(deposit.Position, deposit.Footprint), world.FindFill(deposit.Fill)?.SecondsToRemove ?? 0f)),
                solid.Where(IsOfTeam).Select(building => new OwnBuilding(new NavFootprint(building.Position, building.Footprint), building.IsUnderConstruction == true)),
                BarriersIn(view, definitions.ModeOrDefault(settings.Mode).Glades),
                solid.Where(building => !IsOfTeam(building)).Select(building => new NavFootprint(building.Position, building.Footprint)),
                view.Buildings.Where(IsOfTeam).SelectMany(building => building.Way)),
            definitions.Rules);
    }

    /// <summary>The way to a site on <paramref name="ground"/>, for anybody of <paramref name="side"/>, from what it sees in <paramref name="view"/>.</summary>
    /// <param name="chosen">The Units that are to be sent there (<see cref="WayFor"/>); none for anybody.</param>
    internal ValueList<EntityId>? WayTo(MatchView view, MatchDefinitions definitions, MatchStartSettings settings, SideId side, NavFootprint ground, IReadOnlyList<EntityId>? chosen = null)
    {
        Look(view, definitions, settings, side);
        IEnumerable<UnitView> builders = view.Units.Where(unit => unit.Side == side && definitions.GetUnit(unit.Definition).CanBuild);
        return WayFor(
            ground,
            view.Buildings.Where(building => building.Side == side && building.IsUnderConstruction == false && definitions.GetBuilding(building.Definition).IsHq).Select(hq => new NavFootprint(hq.Position, hq.Footprint)),
            builders.Select(unit => unit.Position),
            chosen is { Count: > 0 } ? [.. builders.Where(unit => chosen.Contains(unit.Id)).Select(unit => unit.Position)] : []);
    }

    /// <summary>
    /// The way to a new site: where those the player has <paramref name="chosen"/> can get to its start it is the same as for anybody, and otherwise it begins where they are, as they would cut it
    /// once they are sent. When they can't cut any, or nobody is chosen, it is that of all <paramref name="builders"/>.
    /// </summary>
    internal ValueList<EntityId>? WayFor(NavFootprint site, IEnumerable<NavFootprint> hqs, IEnumerable<Vector3> builders, IReadOnlyList<Vector3> chosen) =>
        (chosen.Count > 0 ? WayTo(site, hqs, chosen, sent: true) : null) ?? WayTo(site, hqs, builders);

    private static IEnumerable<NavFootprint> BarriersIn(MatchView view, GladesRecord? rules)
    {
        foreach (GladeView glade in view.Glades?.All ?? [])
        {
            if (!rules!.GetCover(glade.Cover).CarriesPeople)
            {
                CoverScreen screen = glade.Screen();
                foreach (NavFootprint cell in CoverOf(screen, cell => screen[cell]))
                {
                    yield return cell;
                }
            }
        }

        if (view.Events is { Ramp: { IsOpen: false } ramp } events)
        {
            yield return new NavFootprint(events.Grounds[ramp.Ground].Position, events.Grounds[ramp.Ground].Size);
        }

        if (view.Market?.Exchange is Economy.Exchange exchange)
        {
            yield return exchange.NavFootprint;
        }
    }

    /// <summary>The cells of a Cover that stand.</summary>
    internal static IEnumerable<NavFootprint> CoverOf(CoverScreen screen, Predicate<int> stands)
    {
        for (int cell = 0; cell < screen.Count; cell++)
        {
            if (stands(cell))
            {
                yield return new NavFootprint(screen.CenterOf(cell), new Vector2(BuildGrid.CellSize));
            }
        }
    }

    /// <summary>
    /// What has to fall, the first piece first, before somebody can walk to <paramref name="site"/> or to one of the pieces on its own ground: nothing where they can now, and null where no way
    /// can be cut. It is the cheapest way from an HQ of the Side, by what there is to walk and to clear; only where none leads from there does it begin at one of its <paramref name="builders"/>.
    /// Nothing either where no piece has to go for the site: Units find or lose that way themselves.
    /// </summary>
    /// <param name="sent">True when nobody but these <paramref name="builders"/> goes there: then the way begins where they can get to.</param>
    internal ValueList<EntityId>? WayTo(NavFootprint site, IEnumerable<NavFootprint> hqs, IEnumerable<Vector3> builders, bool sent = false)
    {
        _inTheWay.Clear();
        _ground!.FindPieces(site, _padding, _inTheWay);
        if (_inTheWay.Count == 0)
        {
            return [];
        }

        _lastWay = null;
        List<NavFootprint> places = [site, .. _inTheWay.Select(piece => _pieces[piece].Ground)];
        _beside.Clear();
        places.ForEach(place => _ground.FindIslands(place, BesidePiece, _beside));
        List<NavFootprint> homes = [.. hqs];
        List<NavFootprint> units = [.. builders.Select(builder => new NavFootprint(builder, Vector2.Zero))];
        if (units.Exists(unit => IsBeside(unit, BesideUnit)) || (!sent && homes.Exists(hq => IsBeside(hq, BuildGrid.CellSize))))
        {
            return [];
        }

        CutWays fromHqs = _fromHqs;
        if (sent)
        {
            _beside.Clear();
            units.ForEach(unit => _ground.FindIslands(unit, BesideUnit, _beside));
            fromHqs = homes.RemoveAll(hq => !IsBeside(hq, BuildGrid.CellSize)) > 0 ? _fromHqsOfSent : _fromHqs;
        }

        return Cut(fromHqs, homes, places) ?? Cut(sent ? _fromSent : _fromUnits, units, places);
    }

    private ValueList<EntityId>? Cut(CutWays ways, List<NavFootprint> starts, List<NavFootprint> places)
    {
        if (starts.Count == 0)
        {
            return null;
        }

        if (!Take(ways.Starts, starts) || ways.Field == null)
        {
            ways.Field = _ground!.CutFrom(ways.Starts, SecondsFor, _metersPerSecond);
        }

        List<int> way = ways.Field.WayTo(places, BesidePiece);
        _lastWay = way;
        return way.Count == 0 ? null : [.. _ground!.PiecesOn(way, SecondsFor).Where(piece => !_inTheWay.Contains(piece)).Select(piece => _pieces[piece].Id)];
    }

    /// <summary>
    /// The last place that <paramref name="isSeen"/> on the way <see cref="WayTo(NavFootprint, IEnumerable{NavFootprint}, IEnumerable{Vector3}, bool)"/> found last for <paramref name="unit"/>, for one that can't
    /// get to any of its pieces: something must stand where nobody has looked. Null when all of the way was seen.
    /// </summary>
    internal Vector3? LastSeenOnWay(NavFootprint site, Vector3 unit, Predicate<Vector3> isSeen)
    {
        List<int> way = _lastWay ?? _ground!.OpenFrom(new NavFootprint(unit, Vector2.Zero)).WayTo([site, .. _inTheWay.Select(piece => _pieces[piece].Ground)], BesidePiece);
        int unseen = way.FindIndex(corner => !isSeen(_ground!.PointAt(corner)));
        return unseen > 0 ? _ground!.PointAt(way[unseen - 1]) : null;
    }

    private float SecondsFor(int piece) => _sharedPieces.Contains(_pieces[piece].Id) ? 0f : _pieces[piece].SecondsToClear;

    private bool IsBeside(NavFootprint start, float reach)
    {
        _from.Clear();
        _ground!.FindIslands(start, reach, _from);
        return _from.Exists(_beside.Contains);
    }

    /// <summary>The ground of a match without a Map.</summary>
    internal static MapTerrain FlatFor(BuildGrid grid) => MapTerrain.CreateFlat(grid.CellsX, grid.CellsZ);

    /// <summary>Puts <paramref name="now"/> in place of what is in <paramref name="known"/>; true when that was the same already.</summary>
    private static bool Take<T>(List<T> known, IEnumerable<T> now)
        where T : struct, IEquatable<T>
    {
        int count = 0;
        bool isSame = true;
        foreach (T each in now)
        {
            if (count == known.Count)
            {
                isSame = false;
                known.Add(each);
            }
            else if (!known[count].Equals(each))
            {
                isSame = false;
                known[count] = each;
            }

            count++;
        }

        isSame &= count == known.Count;
        known.RemoveRange(count, known.Count - count);
        return isSame;
    }
}
