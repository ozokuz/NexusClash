using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>Where the Bot builds in a world with a fill: Stations where many pieces are in reach, and anything on ground that has to be cleared first when there is no other.</summary>
internal sealed partial class BotPlacementPlanner
{
    /// <summary>How many of the best places the match is asked about in one decision. It bounds the work, and no tuning.</summary>
    private const int FillSitesTried = 12;

    /// <summary>The places worked out last for each kind of Station, while the ground is what it was then.</summary>
    private readonly Dictionary<(DefinitionId Station, bool MayClear), (object Version, List<StationSite> Sites)> _fillSites = [];

    /// <summary>Where scouts were sent to find a wood.</summary>
    private readonly HashSet<Vector3> _lookedAt = [];
    private EntityId _lookout;

    /// <summary>True for the Worker that is on its way to ground nobody has seen.</summary>
    public bool IsLookout(BotWorld w, EntityId unit) => unit == _lookout && !unit.IsNone && w.Unit(unit) is { IsAlive: true, Mover.IsMoving: true };

    /// <summary>
    /// Places a Station at the best place in sight among the pieces its Side knows, on open ground if there is any. When the good ones aren't in sight a Worker goes there to look, and one looks
    /// for a wood where none is known.
    /// </summary>
    private bool TryPlaceStationAtFill(BotWorld w, DefinitionId station)
    {
        StationSite? fogged = null;
        for (int pass = 0; pass < 2; pass++)
        {
            bool mayClear = pass == 1;
            foreach (StationSite site in SitesAtFill(w, station, mayClear))
            {
                PlacementCheck check = w.CheckPlacement(station, site.Placement, mayClear);
                if (fogged == null && check.Rejection == PlacementRejection.InFogOfWar)
                {
                    fogged = site;
                }

                if (check.IsValid && !IsSpotThreatenedByVisibleEnemy(w, site.Position, w.Tuning.PlacementThreatRadius)
                    && (w.Match.Stores == null || mayClear || !ClosesAnyoneIn(w, station, site.Placement, site.Position)) && w.PlaceBuilding(station, site.Placement).Applied)
                {
                    ClearStationScout();
                    return true;
                }
            }

            if (fogged is StationSite hidden)
            {
                DispatchStationScout(w, hidden.Nearest, w.RequiredHq.Position);
                return false;
            }
        }

        LookForFill(w);
        return false;
    }

    private List<StationSite> SitesAtFill(BotWorld w, DefinitionId station, bool mayClear)
    {
        BotFillGround ground = w.Fill!;
        if (!_fillSites.TryGetValue((station, mayClear), out (object Version, List<StationSite> Sites) known) || known.Version != ground.Version)
        {
            known = (ground.Version, StationSites.Find(
                w.Match, ground, w.RequiredHq, w.Match.Definitions.GetBuilding(station), w.Roster.WorkerInteractionReach, mayClear, isTaken: null, float.PositiveInfinity, FillSitesTried));
            _fillSites[(station, mayClear)] = known;
        }

        return known.Sites;
    }

    /// <summary>Sends a Worker to the nearest ground nobody has seen, unless one is on its way or some wood is known already.</summary>
    private void LookForFill(BotWorld w)
    {
        if (IsLookout(w, _lookout) || w.Fill!.InReach.Any(piece => !piece.Piece.IsLeftAlone && w.Match.IsGatherable(piece.Piece)))
        {
            return;
        }

        _lookout = EntityId.None;
        if (w.Units.FirstOrDefault(unit => unit is { IsAlive: true, Gathering.HasCargo: false } && !w.IsAbroad(unit.Id) && !BotEconomyDirector.IsGoingInside(w, unit)) is not UnitState scout
            || UnseenGround.Nearest(w, scout.Position, _lookedAt) is not Vector3 goal)
        {
            return;
        }

        _lookedAt.Add(goal);
        _lookout = w.Move(scout.Id, goal, 1.5f).Applied ? scout.Id : EntityId.None;
    }

    /// <summary>How far it is from <paramref name="hq"/> to a building there; where no way is open, the way that Workers would cut, with the clearing as metres.</summary>
    private static float WayTo(BotWorld w, BuildingState hq, Vector3 center, Vector2 footprint)
    {
        float open = w.ApproachFromHq(hq, center, footprint);
        return float.IsInfinity(open) && hq == w.Hq ? w.Fill?.WayTo(center, footprint, w.Roster.WorkerInteractionReach)?.Meters ?? open : open;
    }

    /// <summary>Places <paramref name="type"/> on pieces that its Workers clear first: where that and the way there take least. The spots are those of <see cref="TryPlaceOnRings"/>.</summary>
    private bool TryPlaceOnClearedGround(BotWorld w, DefinitionId type, BuildingState hq, float[] radii, float baseAngle = 0f, int anglesPerRing = RingAngleSteps, float minDistance = 0f)
    {
        if (!w.Match.HasFills || !w.CanSpend(w.BuildingCost(type)))
        {
            return false;
        }

        _tried.Clear();
        Vector2 footprint = w.Footprint(type);
        List<(float Meters, BuildPlacement Cells)> places = [];
        foreach (float radius in radii)
        {
            for (int s = 0; s < anglesPerRing; s++)
            {
                BuildPlacement cells = w.GridPlacementNear(type, BotWorld.OnRing(hq.Position, BotWorld.GetAlternatingRingAngle(baseAngle, s, RingAngleSteps), radius));
                float seconds = _tried.Add(cells) ? w.Match.SecondsToClear(w.Side, type, cells) : 0f;
                if (seconds > 0f && WayTo(w, hq, w.Match.BuildGrid.CenterOf(w.Match.Definitions.GetBuilding(type), cells), footprint) is float way && !float.IsInfinity(way))
                {
                    places.Add((way + (seconds * w.Match.Definitions.Rules.ClearingMetersPerSecond), cells));
                }
            }
        }

        // A stable sort: equal places keep the order of the rings.
        foreach ((float _, BuildPlacement cells) in places.OrderBy(place => place.Meters))
        {
            PlacementCheck check = w.CheckPlacement(type, cells, mayClear: true);
            if (check.IsValid && BotWorld.HorizontalDistance(hq.Position, check.Position) >= minDistance && !IsSpotThreatenedByVisibleEnemy(w, check.Position, w.Tuning.PlacementThreatRadius)
                && w.PlaceBuilding(type, cells).Applied)
            {
                return true;
            }
        }

        return false;
    }
}
