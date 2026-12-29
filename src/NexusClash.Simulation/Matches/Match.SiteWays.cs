using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Matches;

/// <summary>Which sites on pieces of a fill somebody can get to (<see cref="SiteWays"/>), as far as each Team knows.</summary>
public sealed partial class Match
{
    /// <summary>The ground each Team knows, with the versions of what it was worked out from. Not state: whoever asks at another time gets the same answer.</summary>
    private readonly Dictionary<TeamId, (SiteWays Ways, (long Standing, long Known) Version)> _siteWays = [];

    /// <summary>The ground of a match without a Map.</summary>
    private MapTerrain? _flatGround;

    /// <summary><see cref="PlacementRejection.NoWayThere"/> when pieces that <paramref name="side"/> knows of have to go for a site on <paramref name="ground"/> and it knows no way to any of it.</summary>
    private PlacementRejection CheckWay(SideId side, NavFootprint ground)
    {
        float padding = Definitions.Rules.PlacementDepositClearancePadding;
        NavFootprint[] inTheWay =
        [
            .. _deposits.Touching(ground.Center, (ground.Size.X * 0.5f) + padding, (ground.Size.Y * 0.5f) + padding)
                .Where(piece => RemembersPiece(side, piece) && IsInWayOf(ground, piece.Position, piece.Footprint, padding))
                .Select(piece => new NavFootprint(piece.Position, piece.Footprint)),
        ];
        return inTheWay.Length == 0 || SiteWaysOf(side).LeadTo(
            ground,
            inTheWay,
            _buildings.Where(building => building.Side == side && building is { IsAlive: true, IsUnderConstruction: false } && IsHq(building)).Select(hq => new NavFootprint(hq.Position, hq.Footprint)),
            _units.Where(unit => unit.Side == side && unit.IsAlive && Definitions.GetUnit(unit.Definition).CanBuild).Select(unit => unit.Position))
            ? PlacementRejection.None
            : PlacementRejection.NoWayThere;
    }

    private SiteWays SiteWaysOf(SideId side)
    {
        TeamId team = TeamOf(side);
        (long Standing, long Known) version = (_deposits.StandingVersion, Fog.Enabled ? Fog.TeamOf(side).StandingVersion : 0);
        bool isKnown = _siteWays.TryGetValue(team, out (SiteWays Ways, (long Standing, long Known) Version) kept);
        SiteWays ways = kept.Ways ?? new SiteWays();
        ways.Look(
            Map?.Terrain ?? (_flatGround ??= SiteWays.FlatFor(BuildGrid)),
            isKnown && kept.Version == version ? null : _deposits.Where(piece => RemembersPiece(side, piece)).Select(piece => new NavFootprint(piece.Position, piece.Footprint)),
            _buildings.Where(building => building is { IsAlive: true, IsSolid: true } && TeamOf(building.Side) == team)
                .Select(building => new SiteWays.OwnBuilding(new NavFootprint(building.Position, building.Footprint), building.IsUnderConstruction)),
            Definitions.Rules.PlacementDepositClearancePadding);
        _siteWays[team] = (ways, version);
        return ways;
    }

    /// <summary>True for a piece of a fill that stood when the Team of <paramref name="side"/> last looked, which it does at the end of every tick: what its view shows.</summary>
    private bool RemembersPiece(SideId side, DepositState deposit) =>
        deposit.Fill != null && (Fog.Enabled ? Fog.TeamOf(side).RemembersStanding(deposit.Id) : !deposit.IsDepleted);
}
