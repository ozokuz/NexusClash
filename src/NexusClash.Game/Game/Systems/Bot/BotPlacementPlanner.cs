using NexusClash.Simulation.Buildings;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.Worker;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.Construction;
using NexusClash.Systems.FogOfWar;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Orders;
using NexusClash.Simulation.Robots;

namespace NexusClash.Systems.Bot;

/// <summary>Searches for valid, unthreatened building placements and dispatches station scouts for the Bot.</summary>
internal sealed partial class BotPlacementPlanner
{
    private const int RingAngleSteps = 16;
    private static readonly float[] _nearHqRadii = { 7.5f, 10.5f, 13.5f, 17.0f, 21.0f, 25.0f };

    private readonly List<Robot> _visibleEnemyRobotsBuffer = new();
    private Robot? _stationScoutWorker;
    private Deposit? _stationScoutTargetDeposit;

    public void Reset()
    {
        ClearStationScout();
    }

    public bool IsActiveStationScout(Robot? robot)
    {
        if (robot == null || _stationScoutWorker != robot)
        {
            return false;
        }

        if (!GodotObject.IsInstanceValid(robot) || !robot.IsAlive
            || _stationScoutTargetDeposit == null || !GodotObject.IsInstanceValid(_stationScoutTargetDeposit)
            || _stationScoutTargetDeposit.IsDepleted)
        {
            ClearStationScout();
            return false;
        }

        return true;
    }

    public void ClearStationScout()
    {
        _stationScoutWorker = null;
        _stationScoutTargetDeposit = null;
    }

    /// <summary>
    /// Places a Station by the nearest matching Deposit with a site in sight on its level, passing
    /// over Deposits with no room (#114). When none of the nearest has one but some sites are still
    /// fogged, a Worker scouts the nearest such Deposit.
    /// </summary>
    public bool TryPlaceResourceStation(
        SideId controlledSide,
        MatchController controller,
        SideState side,
        BuildingType stationType,
        RawResourceType resourceType)
    {
        MatchConfig config = controller.Config!;
        GoodAmounts cost = config.GetBuildingCost(stationType);
        if (!controller.Goods.CanAfford(side.Side, GoodsContext.SideWide, cost) || side.HQ == null)
        {
            return false;
        }

        Deposit? fogged = null;
        foreach (Deposit targetDeposit in BotQueries.NearestAvailableDeposits(controller, side, resourceType, StationDepositsTried))
        {
            if (TryFindStationSpot(controlledSide, controller, side, stationType, resourceType, targetDeposit, out Vector3 spot, out bool blockedByFog))
            {
                bool placed = BuildingPlacementService.TryPlaceBuilding(controlledSide, stationType, spot, out _, out _, controller);
                if (placed && _stationScoutTargetDeposit == targetDeposit)
                {
                    ClearStationScout();
                }

                return placed;
            }

            if (blockedByFog)
            {
                fogged ??= targetDeposit;
            }
        }

        if (fogged != null)
        {
            DispatchStationScout(side, fogged, BotQueries.GetWorldPosition(side.HQ));
        }

        return false;
    }

    /// <summary>How many of the nearest matching Deposits the Bot looks beside for a Station site.</summary>
    private const int StationDepositsTried = 4;

    private bool TryFindStationSpot(
        SideId controlledSide,
        MatchController controller,
        SideState side,
        BuildingType stationType,
        RawResourceType resourceType,
        Deposit targetDeposit,
        out Vector3 bestSpot,
        out bool anyBlockedByFog)
    {
        MatchConfig config = controller.Config!;
        BotTuningValues tuning = BotQueries.ResolveTuning(config);
        float maxStationRange = config.ResourceStationDepositRange;
        Vector3 depositPos = BotQueries.GetWorldPosition(targetDeposit);
        Vector3 hqPos = BotQueries.GetWorldPosition(side.HQ!);
        Vector3 towardHq = hqPos - depositPos;
        towardHq.Y = 0f;
        float baseAngle = towardHq.LengthSquared() > 0.01f
            ? Mathf.Atan2(towardHq.Z, towardHq.X)
            : 0f;

        float[] radii = { 4.2f, 5.5f, 7.0f, 8.5f, 10.0f };
        const int angleSteps = 16;
        int depositLevel = BotGroundPaths.LevelAt(controller, depositPos);

        bestSpot = Vector3.Zero;
        int bestServedDeposits = -1;
        float bestHqMeters = float.MaxValue;
        bool foundSpot = false;
        anyBlockedByFog = false;

        for (int r = 0; r < radii.Length; r++)
        {
            float radius = Mathf.Min(radii[r], maxStationRange - 1.2f);
            for (int s = 0; s < angleSteps; s++)
            {
                float angle = BotQueries.GetAlternatingRingAngle(baseAngle, s, angleSteps);
                Vector3 candidate = depositPos + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

                PlacementValidationResult validation = BuildingPlacementService.ValidatePlacement(controlledSide, stationType, candidate, controller);
                if (!validation.IsValid)
                {
                    if (validation.Reason == PlacementRejection.InFogOfWar)
                    {
                        anyBlockedByFog = true;
                    }
                    continue;
                }

                if (IsSpotThreatenedByVisibleEnemy(controlledSide, controller, validation.PlacementPosition, tuning.PlacementThreatRadius))
                {
                    continue;
                }

                // Workers shuttle between the station and its Deposits: keep it on their level, not
                // across a Cliff, and somewhere the HQ's Workers can walk to.
                if (BotGroundPaths.LevelAt(controller, validation.PlacementPosition) != depositLevel)
                {
                    continue;
                }

                float hqMeters = BotGroundPaths.FromHq(controller, side.HQ!, validation.PlacementPosition);
                if (float.IsInfinity(hqMeters))
                {
                    continue;
                }

                int served = controller.CountDepositsInRange(validation.PlacementPosition, resourceType, maxStationRange);
                if (served <= 0)
                {
                    continue;
                }

                if (!foundSpot || served > bestServedDeposits || (served == bestServedDeposits && hqMeters < bestHqMeters))
                {
                    foundSpot = true;
                    bestSpot = validation.PlacementPosition;
                    bestServedDeposits = served;
                    bestHqMeters = hqMeters;
                }
            }
        }

        return foundSpot;
    }

    public bool TryPlaceNearHq(SideId controlledSide, MatchController controller, SideState side, BuildingType type, Building? ownHq)
    {
        if (ownHq == null || !GodotObject.IsInstanceValid(ownHq))
        {
            return false;
        }

        Vector3 hqPos = BotQueries.GetWorldPosition(ownHq);
        Vector3 toCenter = Vector3.Zero - hqPos;
        toCenter.Y = 0f;
        float baseAngle = toCenter.LengthSquared() > 0.01f
            ? Mathf.Atan2(toCenter.Z, toCenter.X)
            : 0f;

        return TryPlaceOnRings(controlledSide, controller, side, type, ownHq, baseAngle, _nearHqRadii, RingAngleSteps);
    }

    /// <summary>
    /// Places <paramref name="type"/> at the first valid, safe, short-walk spot on rings of
    /// <paramref name="radii"/> around <paramref name="ownHq"/>, trying angles nearest
    /// <paramref name="baseAngle"/> first; only the first <paramref name="anglesPerRing"/> of the
    /// <see cref="RingAngleSteps"/> angles alternating out from it are tried.
    /// </summary>
    private bool TryPlaceOnRings(
        SideId controlledSide, MatchController controller, SideState side, BuildingType type, Building ownHq,
        float baseAngle, float[] radii, int anglesPerRing)
    {
        MatchConfig config = controller.Config!;
        BotTuningValues tuning = BotQueries.ResolveTuning(config);
        GoodAmounts cost = config.GetBuildingCost(type);
        if (!controller.Goods.CanAfford(side.Side, GoodsContext.SideWide, cost))
        {
            return false;
        }

        Vector3 hqPos = BotQueries.GetWorldPosition(ownHq);

        // Pass 1: prefer extra breathing room between buildings so NavMesh lanes stay wide.
        // Pass 2: accept any valid placement if the HQ perimeter is tight.
        for (int pass = 0; pass < 2; pass++)
        {
            bool requireExtraSpacing = pass == 0;
            for (int r = 0; r < radii.Length; r++)
            {
                float radius = radii[r];
                for (int s = 0; s < anglesPerRing; s++)
                {
                    float angle = BotQueries.GetAlternatingRingAngle(baseAngle, s, RingAngleSteps);
                    Vector3 candidate = hqPos + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

                    PlacementValidationResult validation = BuildingPlacementService.ValidatePlacement(controlledSide, type, candidate, controller);
                    if (!validation.IsValid)
                    {
                        continue;
                    }

                    if (IsSpotThreatenedByVisibleEnemy(controlledSide, controller, validation.PlacementPosition, tuning.PlacementThreatRadius))
                    {
                        continue;
                    }

                    // Skip spots that are close as the crow flies but a long walk away, such as up a
                    // Cliff whose Ramp is on the far side.
                    if (!IsShortWalkFromHq(controller, ownHq, validation.PlacementPosition, tuning.MaxBuildDetourFactor))
                    {
                        continue;
                    }

                    Vector2 footprint = controller.Config != null ? controller.Config.GetBuildingFootprint(type) : BuildingCatalog.GetFootprintSize(type);
                    if (requireExtraSpacing && IsTooCloseToFriendlyBuilding(side, validation.PlacementPosition, footprint, tuning.PreferredBuildingSeparation))
                    {
                        continue;
                    }

                    if (BuildingPlacementService.TryPlaceBuilding(controlledSide, type, validation.PlacementPosition, out _, out _, controller))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool IsShortWalkFromHq(MatchController controller, Building hq, Vector3 spot, float maxDetourFactor)
    {
        float straight = BotQueries.HorizontalDistance(BotQueries.GetWorldPosition(hq), spot);
        return BotGroundPaths.FromHq(controller, hq, spot) <= straight * maxDetourFactor;
    }

    private void DispatchStationScout(SideState side, Deposit targetDeposit, Vector3 hqPos)
    {
        if (side == null || targetDeposit == null || !GodotObject.IsInstanceValid(targetDeposit) || targetDeposit.IsDepleted)
        {
            return;
        }

        Vector3 depositPos = BotQueries.GetWorldPosition(targetDeposit);
        Vector3 towardHq = hqPos - depositPos;
        towardHq.Y = 0f;
        Vector3 dir = towardHq.LengthSquared() > 0.01f ? towardHq.Normalized() : new Vector3(0f, 0f, 1f);
        Vector3 scoutGoal = targetDeposit.GetClosestEdgePoint(hqPos) + dir * 2.5f;
        scoutGoal.Y = 0f;

        if (_stationScoutWorker != null
            && GodotObject.IsInstanceValid(_stationScoutWorker)
            && _stationScoutWorker.IsAlive
            && _stationScoutWorker.Type == RobotType.Worker
            && _stationScoutTargetDeposit == targetDeposit)
        {
            bool nearGoal = BotQueries.HorizontalSqrDistance(BotQueries.GetWorldPosition(_stationScoutWorker), scoutGoal) <= 3.5f * 3.5f;
            bool moving = _stationScoutWorker.Mover != null && _stationScoutWorker.Mover.HasActivePath;
            if (!nearGoal && !moving)
            {
                RobotCommandService.IssueMoveOrder(_stationScoutWorker, scoutGoal, 1.5f);
            }
            return;
        }

        Robot? bestWorker = null;
        int bestPriority = int.MaxValue;
        float bestDistSqr = float.MaxValue;

        IReadOnlyList<Robot> robots = side.Robots;
        for (int i = 0; i < robots.Count; i++)
        {
            Robot r = robots[i];
            if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive || r.Type != RobotType.Worker || r.Worker == null)
            {
                continue;
            }

            bool isIdle = r.Worker.State == WorkerState.Idle
                || r.Worker.AssignedStation == null
                || !GodotObject.IsInstanceValid(r.Worker.AssignedStation)
                || !r.Worker.AssignedStation.IsOperational;
            int priority = isIdle ? 0 : (r.Worker.HasCargo ? 2 : 1);
            float distSqr = BotQueries.HorizontalSqrDistance(BotQueries.GetWorldPosition(r), scoutGoal);

            if (priority < bestPriority || (priority == bestPriority && distSqr < bestDistSqr))
            {
                bestPriority = priority;
                bestDistSqr = distSqr;
                bestWorker = r;
            }
        }

        if (bestWorker == null)
        {
            return;
        }

        if (RobotCommandService.IssueMoveOrder(bestWorker, scoutGoal, 1.5f).AnyAccepted)
        {
            _stationScoutWorker = bestWorker;
            _stationScoutTargetDeposit = targetDeposit;
        }
    }

    private bool IsSpotThreatenedByVisibleEnemy(SideId controlledSide, MatchController controller, Vector3 worldPos, float radius)
    {
        FogOfWarSystem? fog = controller.FogOfWar;
        if (fog == null || !fog.IsInitialized)
        {
            return false;
        }

        fog.GetVisibleEnemyRobots(controlledSide, _visibleEnemyRobotsBuffer);
        float radiusSqr = radius * radius;
        for (int i = 0; i < _visibleEnemyRobotsBuffer.Count; i++)
        {
            Robot enemy = _visibleEnemyRobotsBuffer[i];
            if (enemy != null && GodotObject.IsInstanceValid(enemy) && enemy.IsAlive && enemy.Type == RobotType.CombatRobot
                && BotQueries.HorizontalSqrDistance(BotQueries.GetWorldPosition(enemy), worldPos) <= radiusSqr)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsTooCloseToFriendlyBuilding(SideState side, Vector3 candidate, Vector2 footprint, float separation)
    {
        float halfX = footprint.X * 0.5f;
        float halfZ = footprint.Y * 0.5f;
        IReadOnlyList<Building> buildings = side.Buildings;

        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b == null || !GodotObject.IsInstanceValid(b) || !b.IsAlive)
            {
                continue;
            }

            Vector3 bPos = BotQueries.GetWorldPosition(b);
            float bHalfX = b.FootprintSize.X * 0.5f;
            float bHalfZ = b.FootprintSize.Y * 0.5f;
            if (Mathf.Abs(candidate.X - bPos.X) < (halfX + bHalfX + separation)
                && Mathf.Abs(candidate.Z - bPos.Z) < (halfZ + bHalfZ + separation))
            {
                return true;
            }
        }

        return false;
    }
}
