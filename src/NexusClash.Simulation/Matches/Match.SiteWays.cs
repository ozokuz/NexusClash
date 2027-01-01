using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The ways that Workers cut to sites deep in a fill (<see cref="SiteWays"/>), as far as each Side knows the ground. A site remembers the pieces on its way (<see cref="BuildingState.Way"/>),
/// and its Workers fell them with those on its own ground, from what they can reach inwards. While somebody works there the way is looked at again from time to time, and at once when nobody
/// can get any further: it stays where it is unless something closed it, or another one is open by then.
/// </summary>
public sealed partial class Match
{
    /// <summary>How often the way of a site is looked at again, in ticks. It bounds the work, and no tuning.</summary>
    private const int LookAtWayEveryTicks = 2 * TickRate.TicksPerSecond;

    /// <summary>The ground each Side knows, with the versions of what it was worked out from. Not state: whoever asks at another time gets the same answer.</summary>
    private readonly Dictionary<SideId, (SiteWays Ways, (long Standing, long Known) Version)> _siteWays = [];

    /// <summary>The ground of a match without a Map.</summary>
    private MapTerrain? _flatGround;

    /// <summary>
    /// <see cref="PlacementRejection.NoWayThere"/> when pieces that <paramref name="side"/> knows of have to go for a building on <paramref name="ground"/> and it knows no way to any of it, not
    /// even one that its Workers could cut. A stake is set by somebody who walks there, so that needs an open one.
    /// </summary>
    private PlacementRejection CheckWay(SideId side, NavFootprint ground, PlacementPurpose purpose) =>
        KnowsPieceInWayOf(side, ground) && !(WayTo(side, ground) is { } way && (way.Count == 0 || purpose != PlacementPurpose.Stake))
            ? PlacementRejection.NoWayThere
            : PlacementRejection.None;

    private bool KnowsPieceInWayOf(SideId side, NavFootprint ground)
    {
        float padding = Definitions.Rules.PlacementDepositClearancePadding;
        return _deposits.Touching(ground.Center, (ground.Size.X * 0.5f) + padding, (ground.Size.Y * 0.5f) + padding)
            .Any(piece => RemembersPiece(side, piece) && IsInWayOf(ground, piece.Position, piece.Footprint, padding));
    }

    /// <summary>What has to fall before somebody of <paramref name="side"/> gets to a site on <paramref name="ground"/>; null when no way can be cut.</summary>
    /// <param name="sent">Who goes there; null for anybody.</param>
    private ValueList<EntityId>? WayTo(SideId side, NavFootprint ground, IEnumerable<UnitState>? sent = null) =>
        SiteWaysOf(side).WayTo(ground, HqsOf(side), (sent ?? BuildersOf(side)).Select(unit => unit.Position), sent != null);

    /// <summary>The same for a new site, from where those of <paramref name="chosen"/> who build can get to (<see cref="SiteWays.WayFor"/>).</summary>
    private ValueList<EntityId>? WayFor(SideId side, NavFootprint ground, IReadOnlyList<EntityId> chosen) => SiteWaysOf(side).WayFor(
        ground, HqsOf(side), BuildersOf(side).Select(unit => unit.Position), [.. BuildersOf(side).Where(unit => chosen.Contains(unit.Id)).Select(unit => unit.Position)]);

    private IEnumerable<NavFootprint> HqsOf(SideId side) =>
        _buildings.Where(building => building.Side == side && building is { IsAlive: true, IsUnderConstruction: false } && IsHq(building)).Select(hq => new NavFootprint(hq.Position, hq.Footprint));

    private IEnumerable<UnitState> BuildersOf(SideId side) => _units.Where(unit => unit.Side == side && unit.IsAlive && Definitions.GetUnit(unit.Definition).CanBuild);

    private SiteWays SiteWaysOf(SideId side)
    {
        TeamId team = TeamOf(side);
        (long Standing, long Known) version = (_deposits.StandingVersion, Fog.Enabled ? Fog.TeamOf(side).StandingVersion : 0);
        bool isKnown = _siteWays.TryGetValue(side, out (SiteWays Ways, (long Standing, long Known) Version) kept);
        SiteWays ways = kept.Ways ?? new SiteWays();
        IEnumerable<BuildingState> own = _buildings.Where(building => building.IsAlive && TeamOf(building.Side) == team);
        ways.Look(
            new SiteWays.Known(
                Map?.Terrain ?? (_flatGround ??= SiteWays.FlatFor(BuildGrid)),
                isKnown && kept.Version == version ? null : _deposits.Where(piece => RemembersPiece(side, piece)).Select(piece => new SiteWays.Piece(piece.Id, FootprintOf(piece), piece.Fill!.SecondsToRemove)),
                own.Where(building => building.IsSolid).Select(building => new SiteWays.OwnBuilding(building.NavFootprint, building.IsUnderConstruction)),
                BarriersKnownTo(side),
                OthersKnownTo(side, team),
                own.SelectMany(building => building.Way)),
            Definitions.Rules);
        _siteWays[side] = (ways, version);
        return ways;
    }

    private IEnumerable<NavFootprint> BarriersKnownTo(SideId side)
    {
        foreach (Glades.GladeState glade in _glades)
        {
            bool[]? known = glade.KnownCuts[(int)side];
            foreach (NavFootprint cell in GladeRules!.GetCover(glade.Cover).CarriesPeople ? [] : SiteWays.CoverOf(glade.Screen, cell => glade.Screen.IsOfRing(cell) && known?[cell] != true))
            {
                yield return cell;
            }
        }

        if (RampBarrier is { } ramp)
        {
            yield return ramp.Value;
        }

        if (_exchange != null)
        {
            yield return _exchange.NavFootprint;
        }
    }

    /// <summary>The buildings of other Teams as <paramref name="side"/> last saw them.</summary>
    private IEnumerable<NavFootprint> OthersKnownTo(SideId side, TeamId team)
    {
        if (!Fog.Enabled)
        {
            return _buildings.Where(building => building is { IsAlive: true, IsSolid: true } && TeamOf(building.Side) != team).Select(building => building.NavFootprint);
        }

        TeamFog fog = Fog.TeamOf(side);
        return fog.DiscoveredBuildings.Select(id => fog.TryGetRememberedBuilding(id, out RememberedBuilding memory) ? memory : null)
            .Where(memory => memory != null && !IsRoof(Definitions.GetBuilding(memory.Definition))).Select(memory => new NavFootprint(memory!.Position, memory.Footprint));
    }

    /// <summary>True for a piece of a fill that stood when the Team of <paramref name="side"/> last looked, which it does at the end of every tick: what its view shows.</summary>
    private bool RemembersPiece(SideId side, DepositState deposit) =>
        deposit.CanBeCleared && (Fog.Enabled ? Fog.TeamOf(side).RemembersStanding(deposit.Id) : !deposit.IsDepleted);

    /// <summary>What the Workers of <paramref name="site"/> may fell next: the pieces on its ground, and those on its way that its Side knows to stand.</summary>
    private List<DepositState> PiecesToClearFor(BuildingState site)
    {
        List<DepositState> pieces = PiecesInWayOf(site.NavFootprint);
        foreach (EntityId id in site.Way)
        {
            if (_deposits.TryGet(id, out DepositState? piece) && StandsFor(site.Side, piece) && !pieces.Contains(piece))
            {
                pieces.Add(piece);
            }
        }

        return pieces;
    }

    /// <summary>
    /// Has <paramref name="site"/> take the way that <paramref name="worker"/> can go from where it stands, for one that can't get to any piece of it. Where that leads over ground nobody has looked
    /// at, something must stand there, so the Worker goes up to it to see. False when there is no way at all, and then the site keeps its own.
    /// </summary>
    private bool TryTakeWayFrom(UnitState worker, BuildingState site)
    {
        ValueList<EntityId> before = site.Way;
        if (WayTo(site.Side, site.NavFootprint, [worker]) is not { } way)
        {
            return false;
        }

        site.Way = way;
        if (TryChoosePiece(worker, PiecesToClearFor(site), out _, out _, out _))
        {
            worker.RepathCooldown = 0f;
            return true;
        }

        if (Fog.Enabled && _siteWays[site.Side].Ways.LastSeenOnWay(site.NavFootprint, worker.Position, point => Fog.CellAt(site.Side, point) != VisibilityState.Unexplored) is Vector3 last
            && !IsWithinReach(worker, last, InteractionReachOf(worker)) && TryFindInteractionPoint(worker, last, Vector2.Zero, InteractionReachOf(worker), out Vector3 point, out Vector3[]? path))
        {
            worker.Mover.TryMoveToValidated(this, point, path, Definitions.Rules.WorkerStopDistance);
            worker.RepathCooldown = Definitions.Rules.WorkerRepathSeconds;
            return true;
        }

        site.Way = before;
        return false;
    }

    /// <summary>Looks at the way of <paramref name="site"/> again when it is time to. Without any its Workers stop, and its Side is told.</summary>
    private void LookAtWay(BuildingState site)
    {
        if (site.Way.Count == 0 || site.Builders.Count == 0 || (_tick + site.Id.Value) % LookAtWayEveryTicks != 0)
        {
            return;
        }

        List<UnitState> workers = [];
        foreach (EntityId id in site.Builders)
        {
            if (_unitsById.TryGetValue(id, out UnitState? worker) && worker.IsAlive)
            {
                workers.Add(worker);
            }
        }

        if (WayTo(site.Side, site.NavFootprint, workers) is { } way)
        {
            site.Way = way;
            return;
        }

        workers.ForEach(HandleConstructionEnded);
        NoteWayLost(site);
    }

    private void NoteWayLost(BuildingState site) => _tickEvents.Add(new SiteWayLost(_tick, site.Side, site.Position, site.Id));
}
