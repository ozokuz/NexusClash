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
        UnitState unit = new(_places, AllocateId(), side, Definitions.GetUnit(definition), position, yaw);
        if (unit.Hero != null)
        {
            HeroOf(side).Take(unit.Id);
        }

        unit.TicksToMeal = FirstTicksOf(unit, Mode.People?.MealSeconds ?? 0);
        unit.TicksOfCare = FirstTicksOf(unit, side == SideId.Neutral || Mode.People == null ? 0 : FactionOf(side).NeedFor(NeedKind.Care)?.Seconds ?? 0);
        unit.Air = NewTankOf(unit);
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
        DropCargoOf(unit);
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
            DefinitionId[] units = [.. OpeningUnitsOf(FactionOf(side))];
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

    /// <summary>The Units <paramref name="faction"/> opens with, one by one: as many Workers as the Match mode says, if it does, in place of the Faction's own.</summary>
    private IEnumerable<DefinitionId> OpeningUnitsOf(FactionRecord faction)
    {
        bool IsWorker(OpeningUnits opening) => Definitions.GetUnit(opening.Unit) is { Gathering: not null, Hero: null };
        OpeningUnits? first = Mode.OpeningWorkers > 0 ? faction.OpeningUnits.FirstOrDefault(IsWorker) : null;
        return faction.OpeningUnits.SelectMany(opening => Enumerable.Repeat(
            opening.Unit, first == null || !IsWorker(opening) ? SimMath.Max(0, opening.Count) : opening == first ? Mode.OpeningWorkers : 0));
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
    /// The Side phase of a tick: what auras, taunts and broken Oaths do to Units (<see cref="TickAuras"/>), then each Side in Seat order takes back a Hero that was away and fits it to its Hoard, runs its Units in entity-id order, shares out its power (<see cref="TickPower"/>), then its
    /// buildings (<see cref="TickBuildingsOf"/>) and its Depots (<see cref="TickHaulers"/>) and the upgrade of its HQ (<see cref="TickTier"/>); then what is neutral, in the same way; then those who took hold of Goods get them (<see cref="HandOutTakings"/>); then come the storms, bombs and the like (<see cref="TickAbilityAreas"/>), the explosions (<see cref="ResolveExplosions"/>) and the victory rule (<see cref="EvaluateVictory"/>).
    /// <paramref name="matchEnded"/> stops Orders, healing and construction.
    /// </summary>
    private void RunSidePhase(bool matchEnded)
    {
        _chargeLooksLeft = ChargeLooksPerTick;
        _airLooksLeft = AirLooksPerTick;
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

            TickPower(side);
            TickBuildingsOf(side, matchEnded);
            if (!matchEnded)
            {
                TickRush(side);
                TickLevy(side);
                TickHaulers(side);
                TickCommonStores(side);
                TickTier(side);
            }
        }

        foreach (EntityId id in UnitIdsOf(SideId.Neutral))
        {
            TickUnit(id, matchEnded);
        }

        TickBuildingsOf(SideId.Neutral, matchEnded);
        HandOutTakings();
        if (!matchEnded)
        {
            TickAbilityAreas();
            TickPiles();
        }

        ResolveExplosions();
        if (!matchEnded)
        {
            TickWeather();
            TickHurt();
            TickWatches();
            TickShifts();
            TickMeals();
            TickCare();
            TickAirSupplies();
            TickMood();
            TickStudies();
            TickSharedCrews();
            TickLinks();
            TickOffers();
            TickMapEvents();
            TickGlades();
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
        if (!matchEnded)
        {
            TickBattery(unit);
            TickAir(unit);
        }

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
        if (unit.CanWork)
        {
            TickCharging(unit);
            TickWayBack(unit);
        }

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

        if (unit.CanWork && unit.NeedTrip == null)
        {
            TickStakeErrand(unit);
            TickRoadWork(unit);
            TickWheelWork(unit);
            TickRace(unit);
            TickDelivery(unit);
            TickGladeErrand(unit);
            TickSurveyParty(unit);
            TickRobotErrand(unit);
        }

        if (!unit.Inside.IsNone || unit.Hero is { IsWall: true } || IsHarnessed(unit) || IsAwayForItself(unit))
        {
            // Its work took it into a building, or it stands as a wall, pulls a Cart or is busy with its battery or its air and can't attack.
            return;
        }

        TickPack(unit);
        TickEscort(unit);
        if (unit.Weapon is WeaponState weapon)
        {
            weapon.ShotCooldown = SimMath.Max(0f, weapon.ShotCooldown - (dt * unit.Conditions.AttackFactor * WoundedAttackSpeedOf(unit, weapon) * FedAttackSpeedOf(unit)));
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

    /// <summary>The walls <see cref="_avoidance"/> knows.</summary>
    private IReadOnlyList<NavWall>? _avoidedWalls;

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
        }

        if (_avoidedWalls != Pathfinder.TerrainWalls)
        {
            // They change only when a rock is gone.
            _avoidedWalls = Pathfinder.TerrainWalls;
            _avoidance.SetTerrainWalls(_avoidedWalls);
        }

        PassThroughPortals();
        _stepAsideClaims.Clear();
        StepOffConstructionSites();
        StepAsideForTeammates();
        _avoidance.SetFootprints(FootprintsInIdOrder());
        _avoidance.Clear();
        foreach (UnitState unit in _units)
        {
            if (unit.IsAlive && unit.Hero is not { IsWall: true } && !unit.Forced.IsLeap && !IsOffItsFeet(unit))
            {
                _avoidance.Add(unit.Mover.PrepareAvoidance(this));
            }
        }

        float dt = TickRate.TickSeconds;
        _avoidance.Resolve(dt);
        _movingUnits.Clear();
        _movingUnits.AddRange(_units);
        RememberPlaces();
        foreach (UnitState unit in _movingUnits)
        {
            if (unit.IsAlive && unit.Forced.IsLeap)
            {
                unit.Mover.ApplyLeap(this, dt);
            }
            else if (unit.IsAlive && unit.Hero is not { IsWall: true } && !IsOffItsFeet(unit))
            {
                unit.Mover.ApplyAvoided(this, dt);
            }
        }

        WatchBorders();
        MoveCarried();
        TickLaboratoriesOnTheWay();
        TickCarts();
        ApplyUnitRemovals();
        ApplyInsideRemovals();
        TickDeposits();
        TickPosts();
        TickRoads();
        TickGates();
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

    /// <summary>Ground height of the Map under <paramref name="point"/>; 0 without a Map.</summary>
    public float GroundHeightAt(Vector3 point) => Map?.Terrain.HeightAt(point) ?? 0f;

    /// <summary>
    /// The navmesh point nearest <paramref name="point"/>, when it lies within
    /// <paramref name="maxSampleDistance"/> across the ground.
    /// </summary>
    /// <param name="closed">What <see cref="ClosedTo"/> says for whoever wants to stand there.</param>
    public bool TrySampleNavMesh(Vector3 point, float maxSampleDistance, out Vector3 sampled, ushort closed = 0)
    {
        sampled = point;
        float vertical = SimMath.Max(maxSampleDistance, 2.5f);
        if (!Pathfinder.TryFindNearestPoint(point, out Vector3 nearest, new Vector3(maxSampleDistance, vertical, maxSampleDistance), closed))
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
    public Vector3[] FindPath(Vector3 from, Vector3 to, ushort closed = 0)
    {
        IReadOnlyList<Vector3> corners = Pathfinder.FindPath(from, to, closed).Corners;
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
        if (!_unitsById.TryGetValue(id, out UnitState? unit) || !unit.IsAlive || unit.IsFlat || unit.Queue.Count > 0 || unit.IsWorking || HasCurrentOrder(unit) || IsPuller(id) || unit.Forced.IsLeap || unit.Hero is { IsWall: true })
        {
            return false;
        }

        if (unit.Weapon is WeaponState weapon && (weapon.Order == CombatOrder.Charging || IsAutoFiring(unit, weapon)))
        {
            return false;
        }

        return !(unit.IsDamaged && !IsStormOn && !IsOutOfMeals(unit) && IsWithinHealRange(unit));
    }

    /// <summary>
    /// True while Unit <paramref name="unit"/> is still carrying out an Order: moving, working, or
    /// fighting one. A charge an Idle Unit started by itself is not one, and neither is hauling or pulling a Cart, so a queued Order replaces it.
    /// </summary>
    private bool HasCurrentOrder(UnitState unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        return unit.Weapon is not { Order: CombatOrder.Charging }
            && (unit.Mover.IsMoving
                || unit.IsWorking
                || HasStakeErrand(unit.Id)
                || HasRoadJob(unit.Id)
                || (_wheelJobs.Count > 0 && !WheelOf(unit.Id).IsNone)
                || IsRacing(unit.Id)
                || IsDelivering(unit.Id)
                || IsAtGlade(unit.Id)
                || IsAwayForItself(unit)
                || unit.Hero is { IsStripping: true }
                || unit.Escort is { IsUnderWay: true }
                || unit.Weapon is { Order: not CombatOrder.Idle })
            && !IsHauler(unit.Id) && !IsPuller(unit.Id);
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
            _places.Change();
            _units.Clear();
            _unitsById.Clear();
            for (int i = 0; i < count; i++)
            {
                UnitState unit = new(_places);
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
