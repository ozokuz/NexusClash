using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Bot;

/// <summary>
/// Searches the Build grid for valid, unthreatened building placements and dispatches station
/// scouts for the Bot: rings of points around an HQ or a Deposit pick the cells nearest them, each
/// placement checked once per search.
/// </summary>
internal sealed partial class BotPlacementPlanner
{
    private const int RingAngleSteps = 16;

    /// <summary>How many of the nearest matching Deposits the Bot looks beside for a Station site.</summary>
    private const int StationDepositsTried = 4;

    /// <summary>How far from a Deposit a scout stands, in metres.</summary>
    private const float ScoutStandOff = 2.5f;

    /// <summary>How far apart it stands when it looks from several sides, and how near a Deposit it counts as having looked, in metres.</summary>
    private const float ScoutStandsApart = 4f;
    private const float ScoutedFromMeters = 8f;

    private readonly float[] _nearHqRadii = { 7.5f, 10.5f, 13.5f, 17.0f, 21.0f, 25.0f };
    private readonly float[] _stationRadii = { 4.2f, 5.5f, 7.0f, 8.5f, 10.0f };
    private readonly int[] _cellSteps = { 0, -1, 1 };
    private readonly List<UnitState> _visibleEnemyUnitsBuffer = new();
    private readonly HashSet<BuildPlacement> _tried = new();
    private EntityId _stationScoutWorker;
    private EntityId _stationScoutTargetDeposit;

    /// <summary>Where scouts stood beside each Deposit so far, and saw no room.</summary>
    private readonly Dictionary<EntityId, List<Vector3>> _scoutedFrom = [];

    /// <summary>Deposits that a scout went round without finding room: what is still hidden there lies inside a fill.</summary>
    private readonly HashSet<EntityId> _scoutedRound = [];

    public bool IsActiveStationScout(BotWorld w, EntityId unit)
    {
        if (unit.IsNone || _stationScoutWorker != unit)
        {
            return false;
        }

        if (!w.IsLive(unit)
            || !w.Match.TryGetDeposit(_stationScoutTargetDeposit, out DepositState deposit)
            || deposit.IsDepleted
            || (_stationScoutTargetDeposit == _siteScoutTarget && IsSiteScoutOver(w)))
        {
            ClearStationScout();
            return false;
        }

        return true;
    }

    public void ClearStationScout()
    {
        _stationScoutWorker = EntityId.None;
        _stationScoutTargetDeposit = EntityId.None;
    }

    /// <summary>
    /// Places a Station by the nearest matching Deposit with a site in sight on its level, passing
    /// over Deposits with no room. When none of the nearest has one but some sites are still
    /// fogged, a Worker scouts the nearest such Deposit, from another side when a fill hides them there.
    /// Where it finds no open ground at all the Station goes on pieces that are cleared for it.
    /// </summary>
    public bool TryPlaceResourceStation(BotWorld w, DefinitionId stationType, DefinitionId good)
    {
        if (!w.CanSpend(w.BuildingCost(stationType)) || w.Hq == null)
        {
            return false;
        }

        DepositState? fogged = null;
        if (w.GathersInFill(good))
        {
            // Where a fill doesn't take the place of Clusters, one of those in sight comes before a search in the fill.
            return (!w.Match.Environment.IsReplaced(good) && w.NearestAvailableDeposits(good, StationDepositsTried).Any(near => TryFindStationSpot(w, stationType, good, near, out BuildPlacement beside, out _) && w.PlaceBuilding(stationType, beside).Applied))
                || TryPlaceStationAtFill(w, stationType);
        }

        foreach (DepositState targetDeposit in w.NearestAvailableDeposits(good, StationDepositsTried))
        {
            if (TryFindStationSpot(w, stationType, good, targetDeposit, out BuildPlacement spot, out bool blockedByFog))
            {
                bool placed = w.PlaceBuilding(stationType, spot).Applied;
                if (placed && _stationScoutTargetDeposit == targetDeposit.Id)
                {
                    ClearStationScout();
                }

                return placed;
            }

            if (blockedByFog && !_scoutedRound.Contains(targetDeposit.Id))
            {
                fogged ??= targetDeposit;
            }
        }

        // A scout finishes its round: what a fill hides changes with every step it takes.
        if (w.Match.HasFills && w.Unit(_stationScoutWorker) is { IsAlive: true } && !_scoutedRound.Contains(_stationScoutTargetDeposit)
            && w.NearestAvailableDeposits(good, StationDepositsTried).Find(near => near.Id == _stationScoutTargetDeposit) is DepositState begun)
        {
            fogged = begun;
        }

        if (fogged != null && !IsScoutLate(w, fogged) && !HasScoutNothingLeftToSee(w, fogged))
        {
            DispatchStationScout(w, fogged, w.Hq.Position);
            return false;
        }

        foreach (DepositState covered in w.Match.HasFills ? w.NearestAvailableDeposits(good, StationDepositsTried) : [])
        {
            if (TryFindStationSpot(w, stationType, good, covered, out BuildPlacement spot, out _, mayClear: true) && w.PlaceBuilding(stationType, spot).Applied)
            {
                ClearStationScout();
                return true;
            }
        }

        if (fogged != null)
        {
            _scoutedRound.Add(fogged.Id);
            _scouting = default;
            ClearStationScout();
        }
        else
        {
            // Whatever has changed since is worth another look.
            _scoutedRound.Clear();
            _scoutedFrom.Clear();
            RestStationSearch(w, stationType);
        }

        return false;
    }

    private bool TryFindStationSpot(
        BotWorld w,
        DefinitionId stationType,
        DefinitionId good,
        DepositState targetDeposit,
        out BuildPlacement bestSpot,
        out bool anyBlockedByFog,
        bool mayClear = false)
    {
        float maxStationRange = w.Rules.StationReachTo(targetDeposit.Fill);
        Vector3 depositPos = targetDeposit.Position;
        Vector3 towardHq = w.Hq!.Position - depositPos;
        towardHq.Y = 0f;
        float baseAngle = SimMath.LengthSquared(towardHq) > 0.01f ? BotWorld.Atan2(towardHq.Z, towardHq.X) : 0f;

        int depositLevel = w.LevelAt(depositPos);

        bestSpot = default;
        _tried.Clear();
        int bestServedDeposits = -1;
        float bestCost = float.MaxValue;
        bool foundSpot = false;
        anyBlockedByFog = false;

        NeighboursRecord? rule = w.Roster.Faction.Neighbours;
        // Where people have to get back for air or a meal, a Station beside two Deposits can be the end of its builder.
        bool looksForGaps = rule != null || w.Match.Stores != null;
        bool anyDepositDoes = w.Match.Definitions.GetBuilding(stationType).GathersAroundDeposits;
        IEnumerable<BuildPlacement> sites = StationRing(w, stationType, depositPos, baseAngle, maxStationRange);
        foreach (BuildPlacement cells in rule == null ? sites : sites.Concat(TouchingSites(w, stationType)))
        {
            if (!_tried.Add(cells))
            {
                continue;
            }

            PlacementCheck validation = w.CheckPlacement(stationType, cells, mayClear);
            if (!validation.IsValid)
            {
                if (validation.Rejection == PlacementRejection.InFogOfWar)
                {
                    anyBlockedByFog = true;
                }

                continue;
            }

            if (IsSpotThreatenedByVisibleEnemy(w, validation.Position, w.Tuning.PlacementThreatRadius))
            {
                continue;
            }

            // Workers shuttle between the station and its Deposits: keep it on their level, not
            // across a Cliff, and somewhere the HQ's Workers can walk to.
            if (w.LevelAt(validation.Position) != depositLevel)
            {
                continue;
            }

            float hqMeters = mayClear ? w.ApproachFromHq(w.Hq!, validation.Position, w.Footprint(stationType)) : w.FromHq(w.Hq!, validation.Position);
            if (float.IsInfinity(hqMeters))
            {
                continue;
            }

            int served = w.CountDepositsInRange(validation.Position, good, unguarded: !w.IsGuarded(targetDeposit));
            if (served <= 0)
            {
                continue;
            }

            // Where nothing is used up, one Deposit serves as well as several, and so it does where pieces have to go first: what counts there is that it stands soon.
            served = anyDepositDoes || mayClear ? 1 : served;
            hqMeters += mayClear ? w.Match.SecondsToClear(w.Side, stationType, validation.Placement) * w.Match.Definitions.Rules.ClearingMetersPerSecond : 0f;
            float cost = rule == null ? hqMeters : (hqMeters * w.Tuning.NeighbourWalkPenalty) - NeighbourGainAt(w, rule, stationType, validation.Position);
            if ((!foundSpot || served > bestServedDeposits || (served == bestServedDeposits && cost < bestCost))
                && (!looksForGaps || !ClosesAnyoneIn(w, stationType, validation.Placement, validation.Position)))
            {
                foundSpot = true;
                bestSpot = validation.Placement;
                bestServedDeposits = served;
                bestCost = cost;
            }
        }

        return foundSpot;
    }

    /// <summary>The sites on rings around a Deposit, those towards the HQ first.</summary>
    private IEnumerable<BuildPlacement> StationRing(BotWorld w, DefinitionId station, Vector3 deposit, float baseAngle, float maxRange)
    {
        foreach (float ringRadius in _stationRadii)
        {
            float radius = SimMath.Min(ringRadius, maxRange - 1.2f);
            for (int s = 0; s < RingAngleSteps; s++)
            {
                float angle = BotWorld.GetAlternatingRingAngle(baseAngle, s, RingAngleSteps);
                yield return w.GridPlacementNear(station, BotWorld.OnRing(deposit, angle, radius));
            }
        }
    }

    /// <summary>
    /// Places <paramref name="type"/> near <paramref name="ownHq"/>: on a Deposit it has a recipe for when there is one, else
    /// anywhere. With <paramref name="mayScout"/> a Worker first looks for such a Deposit, for a while.
    /// </summary>
    public bool TryPlaceNearHq(BotWorld w, DefinitionId type, BuildingState? ownHq, bool mayScout = false)
    {
        if (ownHq == null)
        {
            return false;
        }

        if (w.CanSpend(w.BuildingCost(type)) && TryPlaceOnDeposit(w, type, ownHq, mayScout, out bool placed))
        {
            return placed;
        }

        Vector3 toCenter = -ownHq.Position;
        toCenter.Y = 0f;
        float baseAngle = SimMath.LengthSquared(toCenter) > 0.01f ? BotWorld.Atan2(toCenter.Z, toCenter.X) : 0f;
        return TryPlaceBesideOthers(w, type, ownHq) || TryPlaceByCircle(w, type, ownHq, baseAngle)
            || TryPlaceOnRings(w, type, ownHq, baseAngle, _nearHqRadii, RingAngleSteps) || TryPlaceOnClearedGround(w, type, ownHq, _nearHqRadii);
    }

    /// <summary>
    /// Places <paramref name="type"/> at the first valid, safe, short-walk spot on rings of
    /// <paramref name="radii"/> around <paramref name="ownHq"/>, trying angles nearest
    /// <paramref name="baseAngle"/> first; only the first <paramref name="anglesPerRing"/> of the
    /// <see cref="RingAngleSteps"/> angles alternating out from it are tried. A spot whose snapped
    /// centre lands nearer the HQ than <paramref name="minDistance"/>, or further off than <paramref name="maxDistance"/>, is skipped.
    /// </summary>
    private bool TryPlaceOnRings(BotWorld w, DefinitionId type, BuildingState ownHq, float baseAngle, float[] radii, int anglesPerRing, float minDistance = 0f, float maxDistance = float.PositiveInfinity)
    {
        BotTuningRecord tuning = w.Tuning;
        if (!w.CanSpend(w.BuildingCost(type)))
        {
            return false;
        }

        Vector3 hqPos = ownHq.Position;
        Vector2 footprint = w.Footprint(type);

        // Pass 1: prefer extra breathing room between buildings so navmesh lanes stay wide.
        // Pass 2: accept any valid placement if the HQ perimeter is tight.
        // Where the cold is, both first as far as haulers go from the HQ, and what would freeze only on warm ground: fuel lasts longer where all stands close together.
        int closePasses = w.Match.FeelsCold(w.Side) ? 2 : 0;
        float closeReach = w.Match.Mode.Stores?.DepotReach ?? float.PositiveInfinity;
        for (int pass = 0; pass < closePasses + 2; pass++)
        {
            bool requireExtraSpacing = pass % 2 == 0;
            bool isClose = pass < closePasses;
            bool requireWarmth = isClose && w.Match.WouldFreeze(w.Side, type);
            _tried.Clear();
            foreach (float radius in radii)
            {
                for (int s = 0; s < anglesPerRing; s++)
                {
                    float angle = BotWorld.GetAlternatingRingAngle(baseAngle, s, RingAngleSteps);
                    BuildPlacement cells = w.GridPlacementNear(type, BotWorld.OnRing(hqPos, angle, radius));
                    if (!_tried.Add(cells))
                    {
                        continue;
                    }

                    PlacementCheck validation = w.CheckPlacement(type, cells);
                    if (!validation.IsValid || BotWorld.HorizontalDistance(hqPos, validation.Position) is var meters && (meters < minDistance || meters > maxDistance))
                    {
                        continue;
                    }

                    if (IsSpotThreatenedByVisibleEnemy(w, validation.Position, tuning.PlacementThreatRadius))
                    {
                        continue;
                    }

                    if ((isClose && BotWorld.HorizontalDistance(hqPos, validation.Position) > closeReach) || (requireWarmth && !IsWarmAt(w, validation.Position)))
                    {
                        continue;
                    }

                    // Skip spots that are close as the crow flies but a long walk away, such as up a
                    // Cliff whose Ramp is on the far side.
                    if (!IsShortWalkFromHq(w, ownHq, validation.Position, tuning.MaxBuildDetourFactor))
                    {
                        continue;
                    }

                    if (requireExtraSpacing && IsTooCloseToFriendlyBuilding(w, validation.Position, footprint, tuning.PreferredBuildingSeparation))
                    {
                        continue;
                    }

                    if (w.Roster.Faction.Neighbours != null && ClosesAnyoneIn(w, type, validation.Placement, validation.Position))
                    {
                        continue;
                    }

                    if (w.PlaceBuilding(type, validation.Placement).Applied)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool IsShortWalkFromHq(BotWorld w, BuildingState hq, Vector3 spot, float maxDetourFactor)
    {
        float straight = BotWorld.HorizontalDistance(hq.Position, spot);
        return w.FromHq(hq, spot) <= straight * maxDetourFactor;
    }

    private void DispatchStationScout(BotWorld w, DepositState targetDeposit, Vector3 hqPos)
    {
        if (targetDeposit.IsDepleted)
        {
            return;
        }

        Vector3 scoutGoal = ScoutGoalBeside(w, targetDeposit, hqPos);

        if (w.Unit(_stationScoutWorker) is { IsAlive: true, Gathering: not null } scout && _stationScoutTargetDeposit == targetDeposit.Id)
        {
            bool nearGoal = IsAtScoutGoal(scout, scoutGoal);
            if (!nearGoal && !scout.Mover.HasActivePath)
            {
                w.Move(scout.Id, scoutGoal, 1.5f);
            }

            return;
        }

        UnitState? bestWorker = null;
        int bestPriority = int.MaxValue;
        float bestDistSqr = float.MaxValue;
        foreach (UnitState r in w.Units)
        {
            if (!r.IsAlive || r.Gathering is not GatheringState job || BotEconomyDirector.IsGoingInside(w, r) || w.IsAbroad(r.Id))
            {
                continue;
            }

            bool isIdle = job.Phase == GatheringPhase.Idle || w.Building(job.Station) is not { IsOperational: true };
            int priority = isIdle ? 0 : (job.HasCargo ? 2 : 1);
            float distSqr = BotWorld.HorizontalSqrDistance(r.Position, scoutGoal);
            if (priority < bestPriority || (priority == bestPriority && distSqr < bestDistSqr))
            {
                bestPriority = priority;
                bestDistSqr = distSqr;
                bestWorker = r;
            }
        }

        if (bestWorker != null && w.Move(bestWorker.Id, scoutGoal, 1.5f).Applied)
        {
            _stationScoutWorker = bestWorker.Id;
            _stationScoutTargetDeposit = targetDeposit.Id;
        }
    }

    private static bool IsAtScoutGoal(UnitState scout, Vector3 goal) => BotWorld.HorizontalSqrDistance(scout.Position, goal) <= 3.5f * 3.5f;

    /// <summary>
    /// True once the scout stands beside <paramref name="target"/> and has seen it from every side a fill leaves open. Until then it is sent on whenever it has arrived somewhere
    /// and there is still nothing in sight. Without a fill one side shows all there is.
    /// </summary>
    private bool HasScoutNothingLeftToSee(BotWorld w, DepositState target)
    {
        if (!w.Match.HasFills || _stationScoutTargetDeposit != target.Id || w.Unit(_stationScoutWorker) is not { IsAlive: true, Gathering: not null } scout
            || scout.Mover.HasActivePath)
        {
            return false;
        }

        // It may have been stopped a little short, by pieces nobody had seen before.
        Vector3 goal = ScoutGoalBeside(w, target, w.RequiredHq.Position);
        if (!IsAtScoutGoal(scout, goal) && BotWorld.HorizontalDistance(scout.Position, target.Position) > ScoutedFromMeters)
        {
            return false;
        }

        (_scoutedFrom.TryGetValue(target.Id, out List<Vector3>? stands) ? stands : _scoutedFrom[target.Id] = []).Add(goal);
        return NextScoutGoal(w, target, w.RequiredHq.Position) is not Vector3 next || !w.Move(scout.Id, next, 0.5f).Applied;
    }

    /// <summary>
    /// Where a station scout stands to see round a Deposit: a little out from its footprint, on the
    /// Deposit's own level so a Cliff doesn't hide the sites, and somewhere the HQ's Workers walk
    /// to; the HQ side is tried first. Falls back to the HQ side when no such point is found.
    /// </summary>
    private Vector3 ScoutGoalBeside(BotWorld w, DepositState deposit, Vector3 hqPos)
    {
        if (NextScoutGoal(w, deposit, hqPos) is Vector3 goal)
        {
            return goal;
        }

        Vector3 towardHq = (hqPos - deposit.Position) with { Y = 0f };
        Vector3 dir = SimMath.LengthSquared(towardHq) > 0.01f ? SimMath.Normalize(towardHq) : new Vector3(0f, 0f, 1f);
        Vector3 fallback = Match.ClosestEdgePoint(deposit.Position, deposit.Footprint, hqPos) + (dir * ScoutStandOff);
        fallback.Y = 0f;
        return fallback;
    }

    /// <summary>The first such point from the HQ's side round, or null when there is none. Points where the scout has stood already don't count.</summary>
    private Vector3? NextScoutGoal(BotWorld w, DepositState deposit, Vector3 hqPos)
    {
        const int angleSteps = 16;
        Vector3 depositPos = deposit.Position;
        Vector3 towardHq = (hqPos - depositPos) with { Y = 0f };
        float baseAngle = SimMath.LengthSquared(towardHq) > 0.01f ? BotWorld.Atan2(towardHq.Z, towardHq.X) : BotWorld.Atan2(1f, 0f);
        float radius = (SimMath.Max(deposit.Footprint.X, deposit.Footprint.Y) * 0.5f) + ScoutStandOff;
        int level = w.LevelAt(depositPos);
        for (int s = 0; s < angleSteps; s++)
        {
            Vector3 goal = BotWorld.OnRing(depositPos, BotWorld.GetAlternatingRingAngle(baseAngle, s, angleSteps), radius) with { Y = 0f };
            if (w.LevelAt(goal) == level && (w.Hq is not BuildingState hq || !float.IsInfinity(w.FromHq(hq, goal))) && !WasScouted(goal))
            {
                return goal;
            }
        }

        return null;

        bool WasScouted(Vector3 goal) => _scoutedFrom.TryGetValue(deposit.Id, out List<Vector3>? stands) && stands.Exists(from => BotWorld.HorizontalDistance(from, goal) < ScoutStandsApart);
    }

    private bool IsSpotThreatenedByVisibleEnemy(BotWorld w, Vector3 worldPos, float radius)
    {
        w.GetVisibleEnemyUnits(_visibleEnemyUnitsBuffer);
        float radiusSqr = radius * radius;
        foreach (UnitState enemy in _visibleEnemyUnitsBuffer)
        {
            if (enemy.PicksTargets && BotWorld.HorizontalSqrDistance(enemy.Position, worldPos) <= radiusSqr)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsTooCloseToFriendlyBuilding(BotWorld w, Vector3 candidate, Vector2 footprint, float separation)
    {
        float halfX = footprint.X * 0.5f;
        float halfZ = footprint.Y * 0.5f;
        foreach (BuildingState b in w.Buildings)
        {
            if (!b.IsAlive)
            {
                continue;
            }

            float bHalfX = b.Footprint.X * 0.5f;
            float bHalfZ = b.Footprint.Y * 0.5f;
            if (SimMath.Abs(candidate.X - b.Position.X) < (halfX + bHalfX + separation)
                && SimMath.Abs(candidate.Z - b.Position.Z) < (halfZ + bHalfZ + separation))
            {
                return true;
            }
        }

        return false;
    }
}
