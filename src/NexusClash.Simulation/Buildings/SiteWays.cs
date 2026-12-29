using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Buildings;

/// <summary>
/// Whether anybody can walk to a site on pieces of a fill, or to one of the pieces that have to go for it: the one rule for the match, its preview and that of a LAN Guest.
/// It goes only by what a Team knows, so its answers tell nobody of a piece they haven't found: those the Team knows to stand are in the way, and its own buildings, but
/// neither those of others, which fighters can remove, nor ground it never saw. It keeps the ground it worked out until one of these is another.
/// </summary>
public sealed class SiteWays
{
    /// <summary>How far beside a piece somebody who clears it stands at most. Whatever stands on the Build grid has a corner of a cell right at its edge.</summary>
    private const float BesidePiece = BuildGrid.CellSize * 0.5f;

    /// <summary>From a Unit to a corner of the cell it stands in, and from one right against something to the next that is open.</summary>
    private const float BesideUnit = BuildGrid.CellSize * 0.75f;

    private readonly List<NavFootprint> _pieces = [];
    private readonly List<OwnBuilding> _buildings = [];
    private readonly List<int> _inTheWay = [];
    private readonly List<int> _beside = [];
    private readonly List<int> _from = [];
    private float _padding;
    private MapTerrain? _terrain;
    private KnownGround? _ground;
    private (MatchView View, SideId Side)? _seen;
    private (GeneratedMap? Map, ValueList<int> Gone)? _map;

    /// <summary>A building of the Team, which stands in the way unless its own ground has to be cleared first.</summary>
    internal readonly record struct OwnBuilding(NavFootprint Ground, bool IsUnderConstruction);

    /// <summary>Takes in what a Team knows now, and works the ground out anew only when that is something else.</summary>
    /// <param name="pieces">The pieces it knows to stand; null when they are the same as before.</param>
    /// <param name="buildings">All of its buildings that Units walk around.</param>
    /// <param name="padding">How far a site keeps from a piece (<see cref="MatchRulesRecord.PlacementDepositClearancePadding"/>).</param>
    internal void Look(MapTerrain terrain, IEnumerable<NavFootprint>? pieces, IEnumerable<OwnBuilding> buildings, float padding)
    {
        _padding = padding;
        bool isSame = Take(_buildings, buildings) & (pieces == null || Take(_pieces, pieces)) & ReferenceEquals(terrain, _terrain);
        if (isSame && _ground != null)
        {
            return;
        }

        if (_ground == null || !ReferenceEquals(terrain, _terrain))
        {
            (_terrain, _ground) = (terrain, new KnownGround(terrain));
        }

        _ground.Lay(_pieces, _buildings
            .Where(building => !building.IsUnderConstruction || !_pieces.Exists(piece => Match.IsInWayOf(building.Ground, piece.Center, piece.Size, padding)))
            .Select(building => building.Ground));
    }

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
        Look(
            terrain,
            view.Deposits.Where(deposit => deposit.Fill != null && !deposit.IsDepleted).Select(deposit => new NavFootprint(deposit.Position, deposit.Footprint)),
            view.Buildings
                .Where(building => view.SideOf(building.Side)?.Team is TeamId other && other == team && !Match.IsRoof(definitions.GetBuilding(building.Definition)))
                .Select(building => new OwnBuilding(new NavFootprint(building.Position, building.Footprint), building.IsUnderConstruction == true)),
            definitions.Rules.PlacementDepositClearancePadding);
    }

    /// <summary>
    /// True when somebody can walk to <paramref name="site"/> or to one of the pieces that have to go for it, from one of the <paramref name="hqs"/> of its Side or from
    /// where one of its Units that can build stands now: those on the far side of a wood count too. True as well where no piece has to go: Units find or lose that way themselves.
    /// </summary>
    internal bool LeadTo(NavFootprint site, IEnumerable<NavFootprint> hqs, IEnumerable<Vector3> builders)
    {
        _inTheWay.Clear();
        _ground!.FindPieces(site, _padding, _inTheWay);
        if (_inTheWay.Count == 0)
        {
            return true;
        }

        _beside.Clear();
        _ground.FindIslands(site, BesidePiece, _beside);
        foreach (int piece in _inTheWay)
        {
            _ground.FindIslands(_pieces[piece], BesidePiece, _beside);
        }

        return _beside.Count > 0
            && (hqs.Any(hq => IsBeside(hq, BuildGrid.CellSize)) || builders.Any(builder => IsBeside(new NavFootprint(builder, Vector2.Zero), BesideUnit)));
    }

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
        where T : struct, System.IEquatable<T>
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
