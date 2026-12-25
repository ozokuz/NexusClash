using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Heroes;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Profiling;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The match's Units and the two phases of its tick that run them.
/// <list type="number">
/// <item><see cref="RunSidePhase"/>: each Side in Seat order runs its Units in entity-id order
/// (HQ healing, then its Order queue, then its gathering or building, then its weapon), then its buildings in
/// entity-id order (a Turret fires in its building's slot). Damage lands at once; dead entities
/// stay in the match, skipped by targeting, until the removal point.</item>
/// <item>The game runs Defeats and the Bots in between (until #19 and #23).</item>
/// <item><see cref="RunMovementPhase"/>: every live Unit in entity-id order picks its path
/// velocity, <see cref="UnitAvoidance"/> bends them all around each other at once, then every
/// Unit moves in entity-id order. Then comes the tick's one removal point: dead Units, those
/// killed inside buildings, then destroyed buildings, leave the match in entity-id order, each with an <see cref="EntityDestroyed"/> event.
/// Deposits grow and come back there too, before the buildings leave.</item>
/// </list>
/// </summary>
public sealed partial class Match
{
    private readonly List<UnitState> _units = new();

    /// <summary>Those who move this tick: a Hero that lands can damage a building so much that its crew comes out meanwhile.</summary>
    private readonly List<UnitState> _movingUnits = new();
    private readonly Dictionary<EntityId, UnitState> _unitsById = new();
    private UnitAvoidance? _avoidance;

    /// <summary>Every Unit in entity-id order; dead ones stay until the end of the movement phase.</summary>
    public IReadOnlyList<UnitState> Units => _units;

    public bool TryGetUnit(EntityId id, out UnitState unit)
    {
        return _unitsById.TryGetValue(id, out unit!);
    }

    public UnitState GetUnit(EntityId id)
    {
        return _unitsById.TryGetValue(id, out UnitState? unit)
            ? unit
            : throw new KeyNotFoundException($"The match has no Unit {id}.");
    }

    /// <summary>
    /// Adds a Unit of <paramref name="definition"/> for <paramref name="side"/> standing at
    /// <paramref name="position"/> (the caller puts it on the ground and the navmesh) facing <paramref name="yaw"/>.
    /// A neutral one stands where it is; <see cref="SpawnNeutral"/> gives it another goal.
    /// </summary>
    public EntityId SpawnUnit(SideId side, DefinitionId definition, Vector3 position, float yaw = 0f) => side == SideId.Neutral
        ? SpawnNeutral(definition, position, NeutralGoal.Stand(), yaw)
        : AddUnit(side, definition, position, yaw).Id;

    private UnitState AddUnit(SideId side, DefinitionId definition, Vector3 position, float yaw)
    {
        UnitState unit = new(AllocateId(), side, Definitions.GetUnit(definition), position, yaw);
        if (unit.Hero != null)
        {
            HeroOf(side).Take(unit.Id);
        }

        unit.Mover.ResetPriority(this);
        _units.Add(unit);
        _unitsById.Add(unit.Id, unit);
        return unit;
    }

    /// <summary>Deals <paramref name="amount"/> damage to Unit <paramref name="id"/> at once. True when the hit killed it.</summary>
    private bool DamageUnit(EntityId id, int amount)
    {
        if (!_unitsById.TryGetValue(id, out UnitState? unit) || !unit.TakeDamage(amount))
        {
            return false;
        }

        unit.Mover.Disable(this);
        DropWall(unit);
        ClearWork(unit);
        unit.Queue.Clear();
        return true;
    }

    /// <summary>
    /// Spawns every Side's opening Units, as its Faction lists them, on an arc round its starting HQ,
    /// facing its first enemy's HQ, each on the ground of the navmesh near its spot.
    /// </summary>
    private void SpawnOpeningUnits()
    {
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
            DefinitionId[] units = [.. FactionOf(side).OpeningUnits.SelectMany(opening => Enumerable.Repeat(opening.Unit, SimMath.Max(0, opening.Count)))];
            int count = units.Length;
            for (int i = 0; i < count; i++)
            {
                double t = count > 1 ? (i / (double)(count - 1)) - 0.5 : 0.0;
                double angle = baseAngle + (t * SimMath.Pi * 0.75);
                Vector3 spot = hq.Position + new Vector3(
                    (float)(SimMath.Cos(angle) * spawnRadius), 0f, (float)(SimMath.Sin(angle) * spawnRadius));
                Vector3 at = TrySampleNavMesh(spot, Definitions.Rules.OpeningWorkerSampleDistance, out Vector3 sampled) ? sampled : spot;
                at.Y = GroundHeightAt(at);
                SpawnUnit(side, units[i], at, yaw);
            }
        }
    }

    /// <summary>Turns Unit <paramref name="id"/> to face <paramref name="point"/> (attacking it).</summary>
    private void FaceUnit(EntityId id, Vector3 point)
    {
        if (!_unitsById.TryGetValue(id, out UnitState? unit))
        {
            return;
        }

        float dx = point.X - unit.Position.X;
        float dz = point.Z - unit.Position.Z;
        if (dx * dx + dz * dz > 0.001f)
        {
            unit.Yaw = (float)SimMath.Atan2(dx, dz);
        }
    }

    /// <summary>
    /// The Side phase of a tick: what auras, taunts and broken Oaths do to Units (<see cref="TickAuras"/>), then each Side in Seat order takes back a Hero that was away and fits it to its Hoard, runs its Units in entity-id order, then its
    /// buildings (<see cref="TickBuildingsOf"/>); then what is neutral, in the same way; then come the storms, bombs and the like (<see cref="TickAbilityAreas"/>), the explosions (<see cref="ResolveExplosions"/>) and the victory rule (<see cref="EvaluateVictory"/>).
    /// <paramref name="matchEnded"/> stops Orders, healing and construction.
    /// </summary>
    private void RunSidePhase(bool matchEnded)
    {
        if (!matchEnded)
        {
            TickAuras();
            TickDrums();
            TickGuards();
            TickTaunts();
            TickKnownWays();
            WeakenOathbreakers();
        }

        foreach (SideId side in MatchFormats.Sides(Settings.Format))
        {
            if (!matchEnded)
            {
                TickHeroAway(side);
                GrowWithHoard(side);
            }

            foreach (EntityId id in UnitIdsOf(side))
            {
                TickUnit(id, matchEnded);
            }

            if (!matchEnded)
            {
                HeroOf(side).Tick(TickRate.TickSeconds);
            }

            TickBuildingsOf(side, matchEnded);
        }

        foreach (EntityId id in UnitIdsOf(SideId.Neutral))
        {
            TickUnit(id, matchEnded);
        }

        TickBuildingsOf(SideId.Neutral, matchEnded);
        if (!matchEnded)
        {
            TickAbilityAreas();
            TickPiles();
        }

        ResolveExplosions();
        if (!matchEnded)
        {
            TickEconomy();
        }

        EvaluateVictory();
    }

    /// <summary>
    /// Runs one tick of Unit <paramref name="id"/>'s Side-phase step alone: its conditions, HQ healing, its Order
    /// queue or its goal, its gathering or building, then its weapon. <see cref="RunSidePhase"/> runs it for every Unit.
    /// </summary>
    private void TickUnit(EntityId id, bool matchEnded)
    {
        if (!_unitsById.TryGetValue(id, out UnitState? unit) || !unit.IsAlive)
        {
            return;
        }

        if (!matchEnded)
        {
            unit.Conditions.Tick(TickRate.TickSeconds);
            TickChallenge(unit);
            TickMuster(unit);
            if (unit.Hero is HeroState hero)
            {
                TickHero(unit, hero);
            }
        }

        TickHqHealing(unit, matchEnded);
        UnitState? taunter = TaunterOf(unit, matchEnded);
        if (!unit.CanAct)
        {
            return;
        }

        if (taunter != null && unit.Weapon is WeaponState taunted)
        {
            AttackTaunter(unit, taunted, taunter);
            return;
        }

        TickOrderQueue(unit);
        if (matchEnded)
        {
            return;
        }

        const float dt = TickRate.TickSeconds;
        unit.RepathCooldown = SimMath.Max(0f, unit.RepathCooldown - dt);
        TickGoal(unit);
        ISimulationProfiler? profiler = _profiler;
        if (unit.IsWorking && unit.CanWork)
        {
            if (profiler == null)
            {
                TickWork(unit);
            }
            else
            {
                profiler.BeginSection(SimulationProfileSection.WorkersAndGathering);
                try
                {
                    TickWork(unit);
                }
                finally
                {
                    profiler.EndSection(SimulationProfileSection.WorkersAndGathering);
                }
            }
        }

        if (unit.CanWork)
        {
            TickStakeErrand(unit);
            TickRace(unit);
        }

        if (!unit.Inside.IsNone || unit.Hero is { IsWall: true })
        {
            // Its work took it into a building, or it stands as a wall and can't attack.
            return;
        }

        TickEscort(unit);
        if (unit.Weapon is WeaponState weapon)
        {
            weapon.ShotCooldown = SimMath.Max(0f, weapon.ShotCooldown - (dt * unit.Conditions.AttackFactor * WoundedAttackSpeedOf(unit, weapon)));
            if (profiler == null)
            {
                TickCombat(unit, weapon);
            }
            else
            {
                profiler.BeginSection(SimulationProfileSection.CombatAndShots);
                try
                {
                    TickCombat(unit, weapon);
                }
                finally
                {
                    profiler.EndSection(SimulationProfileSection.CombatAndShots);
                }
            }
        }
    }

    /// <summary>
    /// The movement phase of a tick: every live Unit in entity-id order picks its path velocity,
    /// avoidance bends them all at once, every Unit moves, then dead Units and destroyed buildings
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
            _avoidance = new UnitAvoidance(new AvoidanceTuning(
                rules.AvoidanceNeighbourDistance,
                rules.AvoidanceTimeHorizon,
                rules.AvoidanceWallTimeHorizon,
                rules.AvoidanceFootprintWallSlack,
                rules.AvoidancePairClearanceShare,
                rules.AvoidanceMaxNeighbours));
            _avoidance.SetTerrainWalls(Pathfinder.TerrainWalls);
        }

        PassThroughPortals();
        _stepAsideClaims.Clear();
        StepOffConstructionSites();
        StepAsideForTeammates();
        _avoidance.SetFootprints(FootprintsInIdOrder());
        _avoidance.Clear();
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && unit.Hero is not { IsWall: true } && !unit.Forced.IsLeap)
            {
                _avoidance.Add(unit.Mover.PrepareAvoidance(this));
            }
        }

        float dt = TickRate.TickSeconds;
        _avoidance.Resolve(dt);
        _movingUnits.Clear();
        _movingUnits.AddRange(_units);
        foreach (UnitState unit in _movingUnits)
        {
            if (unit.IsAlive && unit.Forced.IsLeap)
            {
                unit.Mover.ApplyLeap(this, dt);
            }
            else if (unit.IsAlive && unit.Hero is not { IsWall: true })
            {
                unit.Mover.ApplyAvoided(this, dt);
            }
        }

        ApplyUnitRemovals();
        ApplyInsideRemovals();
        TickDeposits();
        ApplyBuildingRemovals();
        TickOaths();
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

    /// <summary>Drops dead Units from <see cref="Units"/> in entity-id order, each with an <see cref="EntityDestroyed"/> event.</summary>
    private void ApplyUnitRemovals()
    {
        int kept = 0;
        for (int i = 0; i < _units.Count; i++)
        {
            UnitState unit = _units[i];
            if (unit.IsAlive)
            {
                _units[kept++] = unit;
                continue;
            }

            _unitsById.Remove(unit.Id);
            ReturnStolen(unit);
            NoteHeroLost(unit);
            SalvageFrom(unit);
            NoteLost(unit.Side);
            LeaveWreckOf(unit);
            DropCarried(unit);
            _tickEvents.Add(new EntityDestroyed(_tick, unit.Side, unit.Position, unit.Id));
        }

        _units.RemoveRange(kept, _units.Count - kept);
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

        if (UnitMover.FlatDistance(nearest, point) > maxSampleDistance)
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

    /// <summary>
    /// True when Unit <paramref name="id"/> is Idle: alive, no current Order, an empty Order queue,
    /// not charging or firing at anything, and not recovering health at an HQ.
    /// </summary>
    public bool IsUnitIdle(EntityId id)
    {
        if (!_unitsById.TryGetValue(id, out UnitState? unit) || !unit.IsAlive || unit.Queue.Count > 0 || HasCurrentOrder(unit) || unit.Forced.IsLeap || unit.Hero is { IsWall: true })
        {
            return false;
        }

        if (unit.Weapon is WeaponState weapon && (weapon.Order == CombatOrder.Charging || IsAutoFiring(unit, weapon)))
        {
            return false;
        }

        return !(unit.IsDamaged && IsWithinHealRange(unit));
    }

    /// <summary>
    /// True while Unit <paramref name="unit"/> is still carrying out an Order: moving, working, or
    /// fighting one. A charge an Idle Unit started by itself is not one, so a queued Order replaces it.
    /// </summary>
    private bool HasCurrentOrder(UnitState unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        return unit.Weapon is not { Order: CombatOrder.Charging }
            && (unit.Mover.IsMoving
                || unit.IsWorking
                || HasStakeErrand(unit.Id)
                || IsRacing(unit.Id)
                || unit.Hero is { IsStripping: true }
                || unit.Escort is { IsUnderWay: true }
                || unit.Weapon is { Order: not CombatOrder.Idle });
    }

    /// <summary>True when Unit <paramref name="unit"/> stands within heal range of a finished HQ of its Side, or for a Hero of its own Hero building.</summary>
    private bool IsWithinHealRange(UnitState unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (!unit.IsAlive)
        {
            return false;
        }

        float range = Definitions.Rules.UnitHqHealRange;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == unit.Side && building.IsOperational && (IsHq(building) || (unit.Hero != null && IsHeroHomeOf(building, unit)))
                && DistanceToEdge(building, unit.Position) <= range + 0.001f)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when the Unit is standing still with nothing to do, so it recovers at an HQ.</summary>
    private bool IsStandingIdle(UnitState unit)
    {
        return unit.IsAlive
            && !unit.Mover.IsMoving
            && !unit.IsWorking
            && !HasStakeErrand(unit.Id)
            && !IsRacing(unit.Id)
            && unit.Hero is not ({ IsWall: true } or { IsStripping: true })
            && unit.Escort is not { IsUnderWay: true }
            && !(unit.Weapon is WeaponState weapon && (weapon.Order != CombatOrder.Idle || IsAutoFiring(unit, weapon)));
    }

    private void TickHqHealing(UnitState unit, bool matchEnded)
    {
        const float seconds = TickRate.TickSeconds;
        if (matchEnded)
        {
            return;
        }

        MatchRulesRecord rules = Definitions.Rules;
        float eligible = unit.AdvanceRecoveryTimer(seconds, rules.RecoveryDelaySeconds);
        bool idle = IsStandingIdle(unit);
        bool inRange = idle && IsWithinHealRange(unit);
        if (!unit.IsDamaged || eligible <= 0f || rules.UnitHqHealPerSecond <= 0f || !idle || !inRange)
        {
            if (!unit.IsDamaged || !idle || !inRange)
            {
                unit.ClearHealRemainder();
            }

            return;
        }

        unit.ApplyFractionalHealing(rules.UnitHqHealPerSecond * eligible);
    }

    private List<EntityId> UnitIdsOf(SideId side)
    {
        List<EntityId> ids = new();
        foreach (UnitState unit in _units)
        {
            if (unit.Side == side)
            {
                ids.Add(unit.Id);
            }
        }

        return ids;
    }

    /// <summary>The horizontal distance from <paramref name="point"/> to the edge of the building's footprint.</summary>
    internal static float DistanceToEdge(BuildingState building, Vector3 point)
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

    private void WalkUnits(IStateWalker walker)
    {
        int count = _units.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _units.Clear();
            _unitsById.Clear();
            for (int i = 0; i < count; i++)
            {
                UnitState unit = new();
                unit.Walk(walker);
                _units.Add(unit);
                _unitsById.Add(unit.Id, unit);
            }

            return;
        }

        foreach (UnitState unit in _units)
        {
            unit.Walk(walker);
        }
    }
}
