using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Profiling;
using NexusClash.Simulation.Robots;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The match's Robots and the two phases of its tick that run them.
/// <list type="number">
/// <item><see cref="RunSidePhase"/>: each Side in Seat order runs its Robots in entity-id order
/// (HQ healing, then its Order queue, then its Worker Order or its combat), then its buildings in
/// entity-id order (a Turret fires in its building's slot). Damage lands at once; dead entities
/// stay in the match, skipped by targeting, until the removal point.</item>
/// <item>The game runs Defeats and the Bots in between (until #19 and #23).</item>
/// <item><see cref="RunMovementPhase"/>: every live Robot in entity-id order picks its path
/// velocity, <see cref="RobotAvoidance"/> bends them all around each other at once, then every
/// Robot moves in entity-id order. Then comes the tick's one removal point: dead Robots, then
/// destroyed buildings, leave the match in entity-id order, each with an <see cref="EntityDestroyed"/> event.</item>
/// </list>
/// </summary>
public sealed partial class Match
{
    private readonly List<RobotState> _robots = new();
    private readonly Dictionary<EntityId, RobotState> _robotsById = new();
    private RobotAvoidance? _avoidance;

    /// <summary>Every Robot in entity-id order; dead ones stay until the end of the movement phase.</summary>
    public IReadOnlyList<RobotState> Robots => _robots;

    public bool TryGetRobot(EntityId id, out RobotState robot)
    {
        return _robotsById.TryGetValue(id, out robot!);
    }

    public RobotState GetRobot(EntityId id)
    {
        return _robotsById.TryGetValue(id, out RobotState? robot)
            ? robot
            : throw new KeyNotFoundException($"The match has no Robot {id}.");
    }

    /// <summary>
    /// Adds a Robot of <paramref name="definition"/> for <paramref name="side"/> standing at
    /// <paramref name="position"/> (the caller puts it on the ground and the navmesh) facing <paramref name="yaw"/>.
    /// </summary>
    public EntityId SpawnRobot(SideId side, DefinitionId definition, Vector3 position, float yaw = 0f)
    {
        RobotState robot = new(AllocateId(), side, Definitions.GetRobot(definition), position, yaw);
        robot.Mover.ResetPriority(this);
        _robots.Add(robot);
        _robotsById.Add(robot.Id, robot);
        return robot.Id;
    }

    /// <summary>Deals <paramref name="amount"/> damage to Robot <paramref name="id"/> at once. True when the hit killed it.</summary>
    private bool DamageRobot(EntityId id, int amount)
    {
        if (!_robotsById.TryGetValue(id, out RobotState? robot) || !robot.TakeDamage(amount))
        {
            return false;
        }

        robot.Mover.Disable(this);
        if (robot.Worker != null)
        {
            ClearWorkerOrder(robot);
        }

        robot.Queue.Clear();
        return true;
    }

    /// <summary>
    /// Spawns <paramref name="count"/> Workers for every Side on an arc round its starting HQ, facing
    /// its first enemy's HQ, each on the ground of the navmesh near its spot.
    /// </summary>
    private void SpawnOpeningWorkers(int count)
    {
        if (count <= 0)
        {
            return;
        }

        DefinitionId? worker = null;
        foreach (RobotRecord record in Definitions.Robots)
        {
            if (record.IsWorker)
            {
                worker = record.Id;
                break;
            }
        }

        if (worker is not DefinitionId workerDefinition)
        {
            return;
        }

        foreach (SideId side in MatchFormats.Sides(Settings.Format))
        {
            if (!_buildingsById.TryGetValue(StartingHqOf(side), out BuildingState? hq)
                || !_buildingsById.TryGetValue(StartingHqOf(MatchFormats.EnemiesOf(Settings.Format, side)[0]), out BuildingState? enemyHq))
            {
                continue;
            }

            Vector3 toEnemy = enemyHq.Position - hq.Position;
            toEnemy.Y = 0f;
            Vector3 forward = SimMath.LengthSquared(toEnemy) > 0.01f ? SimMath.Normalize(toEnemy) : new Vector3(0f, 0f, -1f);
            double baseAngle = SimMath.Atan2(forward.Z, forward.X);
            float yaw = (float)SimMath.Atan2(forward.X, forward.Z);
            float spawnRadius = (SimMath.Max(hq.Footprint.X, hq.Footprint.Y) * 0.5f) + Definitions.Rules.OpeningWorkerSpacing;
            for (int i = 0; i < count; i++)
            {
                double t = count > 1 ? (i / (double)(count - 1)) - 0.5 : 0.0;
                double angle = baseAngle + (t * SimMath.Pi * 0.75);
                Vector3 spot = hq.Position + new Vector3(
                    (float)(SimMath.Cos(angle) * spawnRadius), 0f, (float)(SimMath.Sin(angle) * spawnRadius));
                Vector3 at = TrySampleNavMesh(spot, Definitions.Rules.OpeningWorkerSampleDistance, out Vector3 sampled) ? sampled : spot;
                at.Y = GroundHeightAt(at);
                SpawnRobot(side, workerDefinition, at, yaw);
            }
        }
    }

    /// <summary>Turns Robot <paramref name="id"/> to face <paramref name="point"/> (attacking it).</summary>
    private void FaceRobot(EntityId id, Vector3 point)
    {
        if (!_robotsById.TryGetValue(id, out RobotState? robot))
        {
            return;
        }

        float dx = point.X - robot.Position.X;
        float dz = point.Z - robot.Position.Z;
        if (dx * dx + dz * dz > 0.001f)
        {
            robot.Yaw = (float)SimMath.Atan2(dx, dz);
        }
    }

    /// <summary>
    /// The Side phase of a tick: each Side in Seat order runs its Robots in entity-id order, then its
    /// buildings (<see cref="TickBuildingsOf"/>), then the victory rule (<see cref="EvaluateVictory"/>).
    /// <paramref name="matchEnded"/> stops Orders, healing and construction.
    /// </summary>
    private void RunSidePhase(bool matchEnded)
    {
        foreach (SideId side in MatchFormats.Sides(Settings.Format))
        {
            foreach (EntityId id in RobotIdsOf(side))
            {
                TickRobot(id, matchEnded);
            }

            TickBuildingsOf(side, matchEnded);
        }

        EvaluateVictory();
    }

    /// <summary>
    /// Runs one tick of Robot <paramref name="id"/>'s Side-phase step alone: HQ healing, its Order
    /// queue, its Worker Order, then its combat. <see cref="RunSidePhase"/> runs it for every Robot.
    /// </summary>
    private void TickRobot(EntityId id, bool matchEnded)
    {
        if (!_robotsById.TryGetValue(id, out RobotState? robot) || !robot.IsAlive)
        {
            return;
        }

        TickHqHealing(robot, matchEnded);
        TickOrderQueue(robot);
        ISimulationProfiler? profiler = _profiler;
        if (robot.Worker != null)
        {
            if (profiler == null)
            {
                TickWorker(robot, matchEnded);
            }
            else
            {
                profiler.BeginSection(SimulationProfileSection.WorkersAndGathering);
                try
                {
                    TickWorker(robot, matchEnded);
                }
                finally
                {
                    profiler.EndSection(SimulationProfileSection.WorkersAndGathering);
                }
            }
        }
        else if (robot.Combat != null)
        {
            if (profiler == null)
            {
                TickCombat(robot, robot.Combat, matchEnded);
            }
            else
            {
                profiler.BeginSection(SimulationProfileSection.CombatAndShots);
                try
                {
                    TickCombat(robot, robot.Combat, matchEnded);
                }
                finally
                {
                    profiler.EndSection(SimulationProfileSection.CombatAndShots);
                }
            }
        }
    }

    /// <summary>
    /// The movement phase of a tick: every live Robot in entity-id order picks its path velocity,
    /// avoidance bends them all at once, every Robot moves, then dead Robots and destroyed buildings
    /// leave the match: the tick's one removal point.
    /// </summary>
    private void RunMovementPhase()
    {
        ISimulationProfiler? profiler = _profiler;
        if (profiler == null)
        {
            RunMovementPhaseCore();
            return;
        }

        profiler.BeginSection(SimulationProfileSection.MovementAndAvoidance);
        try
        {
            RunMovementPhaseCore();
        }
        finally
        {
            profiler.EndSection(SimulationProfileSection.MovementAndAvoidance);
        }
    }

    private void RunMovementPhaseCore()
    {
        MatchRulesRecord rules = Definitions.Rules;
        if (_avoidance == null)
        {
            _avoidance = new RobotAvoidance(new AvoidanceTuning(
                rules.AvoidanceNeighbourDistance,
                rules.AvoidanceTimeHorizon,
                rules.AvoidanceWallTimeHorizon,
                rules.AvoidanceFootprintWallSlack,
                rules.AvoidancePairClearanceShare,
                rules.AvoidanceMaxNeighbours));
            _avoidance.SetTerrainWalls(Pathfinder.TerrainWalls);
        }

        StepAsideForTeammates();
        _avoidance.SetFootprints(FootprintsInIdOrder());
        _avoidance.Clear();
        foreach (RobotState robot in _robots)
        {
            if (robot.IsAlive)
            {
                _avoidance.Add(robot.Mover.PrepareAvoidance(this));
            }
        }

        float dt = TickRate.TickSeconds;
        _avoidance.Resolve(dt);
        foreach (RobotState robot in _robots)
        {
            if (robot.IsAlive)
            {
                robot.Mover.ApplyAvoided(this, dt);
            }
        }

        ApplyRobotRemovals();
        ApplyBuildingRemovals();
    }

    /// <summary>The footprints in the navmesh, in entity-id order: the order their avoidance walls are visited in.</summary>
    private IEnumerable<NavFootprint> FootprintsInIdOrder()
    {
        IReadOnlyDictionary<EntityId, NavFootprint> footprints = Pathfinder.Footprints;
        List<EntityId> ids = new(footprints.Keys);
        ids.Sort();
        foreach (EntityId id in ids)
        {
            yield return footprints[id];
        }
    }

    /// <summary>Drops dead Robots from <see cref="Robots"/> in entity-id order, each with an <see cref="EntityDestroyed"/> event.</summary>
    private void ApplyRobotRemovals()
    {
        int kept = 0;
        for (int i = 0; i < _robots.Count; i++)
        {
            RobotState robot = _robots[i];
            if (robot.IsAlive)
            {
                _robots[kept++] = robot;
                continue;
            }

            _robotsById.Remove(robot.Id);
            _tickEvents.Add(new EntityDestroyed(_tick, robot.Side, robot.Position, robot.Id));
        }

        _robots.RemoveRange(kept, _robots.Count - kept);
    }

    /// <summary>Ground height of the Map under <paramref name="point"/>; 0 without a Map.</summary>
    public float GroundHeightAt(Vector3 point) => Map?.Terrain.HeightAt(point) ?? 0f;

    /// <summary>
    /// The navmesh point nearest <paramref name="point"/>, when it lies within
    /// <paramref name="maxSampleDistance"/> across the ground.
    /// </summary>
    public bool TrySampleNavMesh(Vector3 point, float maxSampleDistance, out Vector3 sampled)
    {
        sampled = point;
        float vertical = SimMath.Max(maxSampleDistance, 2.5f);
        if (!Pathfinder.TryFindNearestPoint(point, out Vector3 nearest, new Vector3(maxSampleDistance, vertical, maxSampleDistance)))
        {
            return false;
        }

        if (RobotMover.FlatDistance(nearest, point) > maxSampleDistance)
        {
            return false;
        }

        sampled = nearest;
        return true;
    }

    /// <summary>The corners of the path from <paramref name="from"/> to <paramref name="to"/>; empty when there is none.</summary>
    public Vector3[] FindPath(Vector3 from, Vector3 to)
    {
        IReadOnlyList<Vector3> corners = Pathfinder.FindPath(from, to).Corners;
        var path = new Vector3[corners.Count];
        for (int i = 0; i < corners.Count; i++)
        {
            path[i] = corners[i];
        }

        return path;
    }

    /// <summary>True when a live Robot that <paramref name="counts"/> accepts has a circle, grown by <paramref name="padding"/>, touching the rectangle.</summary>
    private bool AnyRobotIn(Vector3 center, float halfX, float halfZ, float padding, System.Func<EntityId, bool> counts)
    {
        foreach (RobotState robot in _robots)
        {
            if (!robot.IsAlive || !counts(robot.Id))
            {
                continue;
            }

            float r = robot.Radius + padding;
            Vector3 at = robot.Position;
            float dx = at.X - SimMath.Clamp(at.X, center.X - halfX, center.X + halfX);
            float dz = at.Z - SimMath.Clamp(at.Z, center.Z - halfZ, center.Z + halfZ);
            if ((dx * dx) + (dz * dz) <= r * r)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// True when Robot <paramref name="id"/> is Idle: alive, no current Order, an empty Order queue,
    /// not firing at anything, and not recovering health at an HQ.
    /// </summary>
    public bool IsRobotIdle(EntityId id)
    {
        if (!_robotsById.TryGetValue(id, out RobotState? robot) || !robot.IsAlive || robot.Queue.Count > 0 || HasCurrentOrder(robot))
        {
            return false;
        }

        if (robot.Combat != null && (robot.Combat.Order != CombatOrder.Idle || IsAutoFiring(robot, robot.Combat)))
        {
            return false;
        }

        return !(robot.IsDamaged && IsWithinOwnHqHealRange(robot));
    }

    /// <summary>True while Robot <paramref name="robot"/> is still carrying out an Order: moving, working, or fighting one.</summary>
    private bool HasCurrentOrder(RobotState robot)
    {
        ArgumentNullException.ThrowIfNull(robot);
        return robot.Mover.IsMoving
            || (robot.Worker != null && robot.Worker.State != WorkerState.Idle)
            || (robot.Combat != null && robot.Combat.Order != CombatOrder.Idle);
    }

    /// <summary>True when Robot <paramref name="robot"/> stands within heal range of a finished HQ of its Side.</summary>
    private bool IsWithinOwnHqHealRange(RobotState robot)
    {
        ArgumentNullException.ThrowIfNull(robot);
        if (!robot.IsAlive)
        {
            return false;
        }

        float range = Definitions.Rules.RobotHqHealRange;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == robot.Side && building.IsOperational && IsHq(building)
                && DistanceToEdge(building, robot.Position) <= range + 0.001f)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when the Robot is standing still with nothing to do, so it recovers at an HQ.</summary>
    private bool IsIdleForHealing(RobotState robot)
    {
        return robot.IsAlive
            && !robot.Mover.IsMoving
            && (robot.Worker == null || robot.Worker.State == WorkerState.Idle)
            && !(robot.Combat != null && (robot.Combat.Order != CombatOrder.Idle || IsAutoFiring(robot, robot.Combat)));
    }

    private void TickHqHealing(RobotState robot, bool matchEnded)
    {
        const float seconds = TickRate.TickSeconds;
        if (matchEnded)
        {
            return;
        }

        MatchRulesRecord rules = Definitions.Rules;
        float eligible = robot.AdvanceRecoveryTimer(seconds, rules.RecoveryDelaySeconds);
        bool idle = IsIdleForHealing(robot);
        bool inRange = idle && IsWithinOwnHqHealRange(robot);
        if (!robot.IsDamaged || eligible <= 0f || rules.RobotHqHealPerSecond <= 0f || !idle || !inRange)
        {
            if (!robot.IsDamaged || !idle || !inRange)
            {
                robot.ClearHealRemainder();
            }

            return;
        }

        robot.ApplyFractionalHealing(rules.RobotHqHealPerSecond * eligible);
    }

    private List<EntityId> RobotIdsOf(SideId side)
    {
        List<EntityId> ids = new();
        foreach (RobotState robot in _robots)
        {
            if (robot.Side == side)
            {
                ids.Add(robot.Id);
            }
        }

        return ids;
    }

    /// <summary>The horizontal distance from <paramref name="point"/> to the edge of the building's footprint.</summary>
    private static float DistanceToEdge(BuildingState building, Vector3 point)
    {
        Vector3 edge = ClosestEdgePoint(building.Position, building.Footprint, point);
        float dx = point.X - edge.X;
        float dz = point.Z - edge.Z;
        return SimMath.Sqrt(dx * dx + dz * dz);
    }

    /// <summary>The nearest point of a footprint centred on <paramref name="center"/> to <paramref name="from"/>.</summary>
    internal static Vector3 ClosestEdgePoint(Vector3 center, Vector2 footprint, Vector3 from)
    {
        float halfX = footprint.X * 0.5f;
        float halfZ = footprint.Y * 0.5f;
        return new Vector3(
            SimMath.Clamp(from.X, center.X - halfX, center.X + halfX),
            center.Y,
            SimMath.Clamp(from.Z, center.Z - halfZ, center.Z + halfZ));
    }

    private void WalkRobots(IStateWalker walker)
    {
        int count = _robots.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _robots.Clear();
            _robotsById.Clear();
            for (int i = 0; i < count; i++)
            {
                RobotState robot = new();
                robot.Walk(walker);
                _robots.Add(robot);
                _robotsById.Add(robot.Id, robot);
            }

            return;
        }

        foreach (RobotState robot in _robots)
        {
            robot.Walk(walker);
        }
    }
}
