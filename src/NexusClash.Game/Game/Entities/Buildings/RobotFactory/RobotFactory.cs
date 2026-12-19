using System.Collections.Generic;
using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Systems.Goods;

namespace NexusClash.Entities.Buildings.RobotFactory;

/// <summary>
/// Manages single-active-entry FIFO Robot production for a Robot Factory.
/// Waiting entries reserve neither Robot cap slots nor Stockpile inputs.
/// Cap slot reservation and input charging happen atomically at cycle start,
/// the active build runs to completion while the Factory survives, and completed
/// Robots spawn on reachable NavMesh adjacent to the Factory.
/// </summary>
public sealed partial class RobotFactory : Node
{
    private static readonly float[] spawnRingMargins = { 0.9f, 1.7f, 2.6f, 3.8f };
    private const int SpawnRingSteps = 16;
    private const float EndpointReachTolerance = 1.15f;

    private readonly List<RobotType> waitingQueue = new();

    [Export] private Building? building;
    private bool hasActiveBuild;
    private RobotType activeRobotType;
    private float buildDuration;
    private float buildElapsed;
    private RobotProductionBlockReason blockReason;
    private string blockMessage = string.Empty;
    private bool reservationReleased;
    private bool isPaused;
    private MatchController? boundMatch;

    public event Action<RobotFactory>? ProductionChanged;
    public event Action<RobotFactory, Robot>? RobotSpawned;

    public Building? Building => building ??= GetParentOrNull<Building>();
    public bool HasActiveBuild => hasActiveBuild;
    public RobotType ActiveRobotType => activeRobotType;
    public float BuildDuration => buildDuration;
    public float BuildElapsed => buildElapsed;
    public float BuildProgress => !hasActiveBuild || buildDuration <= 0f ? 0f : Mathf.Clamp(buildElapsed / buildDuration, 0f, 1f);
    public float RemainingSeconds => hasActiveBuild ? Mathf.Max(0f, buildDuration - buildElapsed) : 0f;
    public IReadOnlyList<RobotType> WaitingQueue => waitingQueue;
    public int WaitingCount => waitingQueue.Count;
    public RobotProductionBlockReason BlockReason => blockReason;
    public string BlockMessage => blockMessage;

    /// <summary>
    /// A paused Robot Factory holds its Production queue: the active build stops
    /// advancing and no waiting entry starts. Nothing is refunded.
    /// </summary>
    public bool IsPaused => isPaused;

    /// <summary>
    /// Why the next queued robot cannot start ("Waiting for 3 Metal", "Robot cap
    /// reached"), worked out live from <paramref name="side"/> (the owner's side).
    /// Null when the factory is not held up: idle, building, paused, or about to start.
    /// </summary>
    public string? GetWaitingReason(SideState? side, MatchConfig? config)
    {
        if (isPaused || hasActiveBuild || waitingQueue.Count == 0 || config == null || side == null)
        {
            return null;
        }

        if (side.UsedRobotCap >= config.MaxRobotsPerSide)
        {
            return "Robot cap reached";
        }

        string missing = GoodCatalog.FormatMissing(config.GetRobotBuildCost(waitingQueue[0]), side.Stockpile.Amounts);
        return string.IsNullOrEmpty(missing) ? null : $"Waiting for {missing}";
    }

    /// <summary>Idle / Producing / Waiting / Paused, from the same live state as <see cref="GetWaitingReason"/>.</summary>
    public FactoryStatus GetStatus(SideState? side, MatchConfig? config)
    {
        if (isPaused)
        {
            return FactoryStatus.Paused;
        }

        if (hasActiveBuild)
        {
            return FactoryStatus.Producing;
        }

        if (GetWaitingReason(side, config) != null)
        {
            return FactoryStatus.Waiting;
        }

        return waitingQueue.Count > 0 ? FactoryStatus.Producing : FactoryStatus.Idle;
    }

    public void SetPaused(bool paused, MatchController? match = null)
    {
        if (isPaused == paused)
        {
            return;
        }

        RecordOrder(MatchOrderKind.PauseRobotFactory, paused ? 1 : 0, match);
        isPaused = paused;
        if (!isPaused)
        {
            Building? ownerBuilding = Building;
            MatchController? controller = ResolveMatch(match);
            if (ownerBuilding != null && ownerBuilding.IsOperational && !hasActiveBuild && controller != null)
            {
                TryStartNextBuild(controller);
            }
        }

        ProductionChanged?.Invoke(this);
    }

    /// <summary>Flips the paused state and returns the new value.</summary>
    public bool TogglePaused(MatchController? match = null)
    {
        SetPaused(!isPaused, match);
        return isPaused;
    }

    internal void BindToBuilding(Building? owner)
    {
        if (building != null && building != owner)
        {
            building.Destroyed -= HandleBuildingDestroyed;
        }

        building = owner;
        if (building != null)
        {
            building.Destroyed -= HandleBuildingDestroyed;
            building.Destroyed += HandleBuildingDestroyed;
        }
    }

    public override void _Ready()
    {
        BindToBuilding(building ?? GetParentOrNull<Building>());
    }

    public override void _ExitTree()
    {
        if (building != null)
        {
            building.Destroyed -= HandleBuildingDestroyed;
        }

        ReleaseReservationIfNeeded();
        waitingQueue.Clear();
    }

    internal void ApplyReplicatedState(
        bool paused,
        bool activeBuild,
        RobotType activeType,
        float duration,
        float elapsed,
        RobotProductionBlockReason reason,
        string message,
        IReadOnlyList<RobotType> waiting)
    {
        isPaused = paused;
        hasActiveBuild = activeBuild;
        activeRobotType = activeType;
        buildDuration = duration;
        buildElapsed = elapsed;
        blockReason = reason;
        blockMessage = message ?? string.Empty;
        reservationReleased = true;

        waitingQueue.Clear();
        if (waiting != null)
        {
            for (int i = 0; i < waiting.Count; i++)
            {
                waitingQueue.Add(waiting[i]);
            }
        }

        ProductionChanged?.Invoke(this);
    }

    public bool EnqueueRobot(RobotType type, MatchController? match = null)
    {
        Building? ownerBuilding = Building;
        if (ownerBuilding == null || !ownerBuilding.IsAlive)
        {
            return false;
        }

        RecordOrder(MatchOrderKind.EnqueueRobot, (int)type, match);
        waitingQueue.Add(type);

        MatchController? controller = ResolveMatch(match);
        if (ownerBuilding.IsOperational && !hasActiveBuild && controller != null)
        {
            TryStartNextBuild(controller);
        }

        ProductionChanged?.Invoke(this);
        return true;
    }

    public bool RemoveWaitingEntry(int waitingIndex, MatchController? match = null)
    {
        if (waitingIndex < 0 || waitingIndex >= waitingQueue.Count)
        {
            return false;
        }

        RecordOrder(MatchOrderKind.CancelWaitingRobot, waitingIndex, match);
        waitingQueue.RemoveAt(waitingIndex);

        MatchController? controller = ResolveMatch(match);
        Building? ownerBuilding = Building;
        if (ownerBuilding != null && ownerBuilding.IsOperational && !hasActiveBuild && controller != null)
        {
            if (waitingQueue.Count == 0)
            {
                blockReason = RobotProductionBlockReason.None;
                blockMessage = string.Empty;
            }
            else
            {
                TryStartNextBuild(controller);
            }
        }

        ProductionChanged?.Invoke(this);
        return true;
    }

    public void TickProduction(float deltaTime, MatchController? match = null)
    {
        Building? ownerBuilding = Building;
        if (ownerBuilding == null || !ownerBuilding.IsAlive)
        {
            return;
        }

        MatchController? controller = ResolveMatch(match);
        if (controller == null || controller.Config == null || controller.HasMatchEnded)
        {
            return;
        }

        if (!ownerBuilding.IsOperational)
        {
            blockReason = RobotProductionBlockReason.FactoryNotOperational;
            blockMessage = "Under construction";
            return;
        }

        if (isPaused)
        {
            return;
        }

        if (hasActiveBuild)
        {
            if (deltaTime > 0f)
            {
                buildElapsed += deltaTime;
                if (buildElapsed >= buildDuration)
                {
                    CompleteActiveBuild(controller);
                }
            }
        }

        if (!hasActiveBuild)
        {
            TryStartNextBuild(controller);
        }
    }

    public bool TryStartNextBuild(MatchController? match = null)
    {
        Building? ownerBuilding = Building;
        if (ownerBuilding == null || !ownerBuilding.IsOperational)
        {
            blockReason = RobotProductionBlockReason.FactoryNotOperational;
            blockMessage = "Under construction";
            return false;
        }

        if (hasActiveBuild || isPaused)
        {
            return false;
        }

        if (waitingQueue.Count == 0)
        {
            blockReason = RobotProductionBlockReason.None;
            blockMessage = string.Empty;
            return false;
        }

        MatchController? controller = ResolveMatch(match);
        if (controller == null || controller.Config == null)
        {
            return false;
        }

        SideState side = controller.GetSide(ownerBuilding.Side);
        if (side == null)
        {
            return false;
        }

        RobotType nextType = waitingQueue[0];
        GoodAmounts cost = controller.Config.GetRobotBuildCost(nextType);
        int maxRobots = controller.Config.MaxRobotsPerSide;

        if (!side.TryReserveRobotProduction(cost, maxRobots, out RobotProductionBlockReason reason))
        {
            blockReason = reason;
            blockMessage = reason == RobotProductionBlockReason.RobotCapReached
                ? $"Robot cap reached ({side.UsedRobotCap}/{maxRobots})"
                : BuildingCatalog.FormatShortage(cost, side.Stockpile);
            return false;
        }

        waitingQueue.RemoveAt(0);
        hasActiveBuild = true;
        reservationReleased = false;
        activeRobotType = nextType;
        buildDuration = Mathf.Max(0.05f, controller.Config.GetRobotBuildSeconds(nextType));
        buildElapsed = 0f;
        blockReason = RobotProductionBlockReason.None;
        blockMessage = string.Empty;

        ProductionChanged?.Invoke(this);
        return true;
    }

    private void CompleteActiveBuild(MatchController controller)
    {
        Building? ownerBuilding = Building;
        if (ownerBuilding == null || controller == null)
        {
            return;
        }

        RobotType completedType = activeRobotType;
        hasActiveBuild = false;
        buildElapsed = 0f;
        buildDuration = 0f;
        reservationReleased = true;

        TryFindReachableSpawnPoint(controller, out Vector3 spawnPos, out float spawnYaw);
        Robot spawned = controller.SpawnRobot(ownerBuilding.Side, completedType, spawnPos, spawnYaw, registerImmediately: false);

        SideState side = controller.GetSide(ownerBuilding.Side);
        side?.CompleteRobotReservation(spawned);

        RobotSpawned?.Invoke(this, spawned);
        ProductionChanged?.Invoke(this);
    }

    private void HandleBuildingDestroyed(Building destroyed)
    {
        ReleaseReservationIfNeeded();
        waitingQueue.Clear();
    }

    private void ReleaseReservationIfNeeded()
    {
        if (!hasActiveBuild || reservationReleased)
        {
            return;
        }

        reservationReleased = true;
        hasActiveBuild = false;

        MatchController? controller = boundMatch ?? MatchController.FindFor(this);
        Building? ownerBuilding = Building;
        if (controller != null && ownerBuilding != null)
        {
            controller.GetSide(ownerBuilding.Side)?.ReleaseRobotReservation();
        }
    }

    /// <summary>Reports an order to this factory to the match, for Replays (ADR 0009).</summary>
    private void RecordOrder(MatchOrderKind kind, int value, MatchController? match)
    {
        if (Building is Building owner)
        {
            ResolveMatch(match)?.RecordOrder(MatchOrder.ForBuilding(kind, owner, value));
        }
    }

    private MatchController? ResolveMatch(MatchController? match)
    {
        if (match != null)
        {
            boundMatch = match;
            return match;
        }

        boundMatch ??= MatchController.FindFor(this);
        return boundMatch;
    }

    public bool TryFindReachableSpawnPoint(MatchController? controller, out Vector3 spawnPos, out float spawnYaw)
    {
        Building? ownerBuilding = Building;
        Vector3 center = ownerBuilding != null
            ? (ownerBuilding.IsInsideTree() ? ownerBuilding.GlobalPosition : ownerBuilding.Position)
            : Vector3.Zero;
        return TryFindSpawnPoint(controller, ownerBuilding, center, allowFallback: true, out spawnPos, out spawnYaw);
    }

    internal static bool TryFindHqSpawnPoint(MatchController? controller, Building? hq, out Vector3 spawnPos, out float spawnYaw)
    {
        Vector3 center = hq != null
            ? (hq.IsInsideTree() ? hq.GlobalPosition : hq.Position)
            : Vector3.Zero;
        return TryFindSpawnPoint(controller, hq, center, allowFallback: false, out spawnPos, out spawnYaw);
    }

    private static bool TryFindSpawnPoint(
        MatchController? controller,
        Building? ownerBuilding,
        Vector3 center,
        bool allowFallback,
        out Vector3 spawnPos,
        out float spawnYaw)
    {
        Vector2 footprint = ownerBuilding != null ? ownerBuilding.FootprintSize : new Vector2(4f, 4f);
        float halfX = footprint.X * 0.5f;
        float halfZ = footprint.Y * 0.5f;
        float baseRadius = Mathf.Max(halfX, halfZ);

        Vector3 toArenaCenter = Vector3.Zero - center;
        toArenaCenter.Y = 0f;
        Vector3 forward = toArenaCenter.LengthSquared() > 0.01f ? toArenaCenter.Normalized() : Vector3.Back;
        float baseAngle = Mathf.Atan2(forward.Z, forward.X);
        float fallbackYaw = Mathf.Atan2(forward.X, forward.Z);

        Rid mapRid = ResolveNavigationMap(controller, ownerBuilding);
        Vector3 referencePoint = Vector3.Zero;
        bool hasReference = mapRid.IsValid && TryGetReachabilityReference(mapRid, controller, ownerBuilding, out referencePoint);
        if (!allowFallback && !hasReference)
        {
            spawnPos = default;
            spawnYaw = 0f;
            return false;
        }

        if (mapRid.IsValid)
        {
            // Pass 1: prefer reachable NavMesh outside footprint and clear of other Robots.
            // Pass 2: allow closer proximity to Robots if the perimeter is crowded.
            for (int pass = 0; pass < 2; pass++)
            {
                bool requireRobotClearance = pass == 0;
                for (int r = 0; r < spawnRingMargins.Length; r++)
                {
                    float ringRadius = baseRadius + spawnRingMargins[r];
                    for (int s = 0; s < SpawnRingSteps; s++)
                    {
                        int stepOffset = (s == 0) ? 0 : ((s % 2 == 1) ? (s + 1) / 2 : -(s / 2));
                        float angle = baseAngle + stepOffset * (Mathf.Pi * 2f / SpawnRingSteps);
                        Vector3 candidate = center + new Vector3(Mathf.Cos(angle) * ringRadius, 0f, Mathf.Sin(angle) * ringRadius);

                        if (!MoveToTarget.TrySampleNavMesh(mapRid, candidate, 1.8f, out Vector3 sampled))
                        {
                            continue;
                        }

                        if (IsInsideFootprint(sampled, center, halfX + 0.35f, halfZ + 0.35f))
                        {
                            continue;
                        }

                        if (requireRobotClearance && IsCrowdedByRobots(controller, sampled, 0.95f))
                        {
                            continue;
                        }

                        if (hasReference && !IsPathComplete(mapRid, sampled, referencePoint))
                        {
                            continue;
                        }

                        spawnPos = sampled;
                        Vector3 face = sampled - center;
                        face.Y = 0f;
                        spawnYaw = face.LengthSquared() > 0.01f
                            ? Mathf.Atan2(face.X, face.Z)
                            : fallbackYaw;
                        return true;
                    }
                }
            }
        }

        // Last-resort NavMesh sample near the Factory's front edge
        Vector3 fallback = center + forward * (baseRadius + 1.5f);
        if (allowFallback && mapRid.IsValid && MoveToTarget.TrySampleNavMesh(mapRid, fallback, 8f, out Vector3 fallbackHit))
        {
            spawnPos = fallbackHit;
            spawnYaw = fallbackYaw;
            return true;
        }

        spawnPos = fallback;
        spawnYaw = fallbackYaw;
        return false;
    }

    private static Rid ResolveNavigationMap(MatchController? controller, Building? ownerBuilding)
    {
        if (controller?.NavigationRegion != null
            && GodotObject.IsInstanceValid(controller.NavigationRegion)
            && controller.NavigationRegion.IsInsideTree())
        {
            Rid regionMap = controller.NavigationRegion.GetNavigationMap();
            if (regionMap.IsValid)
            {
                return regionMap;
            }
        }

        if (ownerBuilding != null && ownerBuilding.IsInsideTree())
        {
            return ownerBuilding.GetWorld3D().NavigationMap;
        }

        return default;
    }

    private static bool IsPathComplete(Rid mapRid, Vector3 from, Vector3 to)
    {
        Vector3[] path = NavigationServer3D.MapGetPath(mapRid, from, to, optimize: true);
        if (path == null || path.Length == 0)
        {
            return false;
        }

        Vector3 endPoint = path[^1];
        Vector2 endDelta = new(endPoint.X - to.X, endPoint.Z - to.Z);
        return endDelta.Length() <= EndpointReachTolerance;
    }

    private static bool TryGetReachabilityReference(
        Rid mapRid,
        MatchController? controller,
        Building? ownerBuilding,
        out Vector3 referencePoint)
    {
        referencePoint = Vector3.Zero;
        if (MoveToTarget.TrySampleNavMesh(mapRid, Vector3.Zero, 8f, out Vector3 centerHit))
        {
            referencePoint = centerHit;
            return true;
        }

        if (controller != null && ownerBuilding != null)
        {
            Building? hq = controller.GetSide(ownerBuilding.Side)?.HQ;
            if (hq != null)
            {
                Vector3 hqPos = hq.IsInsideTree() ? hq.GlobalPosition : hq.Position;
                Vector3 toCenter = Vector3.Zero - hqPos;
                toCenter.Y = 0f;
                Vector3 dir = toCenter.LengthSquared() > 0.01f ? toCenter.Normalized() : Vector3.Back;
                Vector3 nearHq = hqPos + dir * (Mathf.Max(hq.FootprintSize.X, hq.FootprintSize.Y) * 0.5f + 2f);
                if (MoveToTarget.TrySampleNavMesh(mapRid, nearHq, 6f, out Vector3 hqHit))
                {
                    referencePoint = hqHit;
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsInsideFootprint(Vector3 point, Vector3 center, float halfX, float halfZ)
    {
        return Mathf.Abs(point.X - center.X) < halfX && Mathf.Abs(point.Z - center.Z) < halfZ;
    }

    private static bool IsCrowdedByRobots(MatchController? controller, Vector3 point, float minDistance)
    {
        if (controller == null)
        {
            return false;
        }

        float minSqr = minDistance * minDistance;
        foreach (SideId side in controller.Sides)
        {
            if (IsCrowdedBySide(controller.GetRobots(side), point, minSqr))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCrowdedBySide(IReadOnlyList<Robot> robots, Vector3 point, float minSqr)
    {
        if (robots == null)
        {
            return false;
        }

        for (int i = 0; i < robots.Count; i++)
        {
            Robot r = robots[i];
            if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive)
            {
                continue;
            }

            Vector3 rPos = r.IsInsideTree() ? r.GlobalPosition : r.Position;
            Vector3 delta = rPos - point;
            delta.Y = 0f;
            if (delta.LengthSquared() < minSqr)
            {
                return true;
            }
        }

        return false;
    }
}
