using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The match's buildings and Construction sites: placement (a side-effect-free check and an order),
/// construction, damage, recovery and Deconstruct. Each live footprint is an obstacle in the
/// pathfinder under the building's entity id. Removed buildings leave the list at the next
/// <see cref="ApplyBuildingRemovals"/>, which also applies the navmesh changes once.
/// </summary>
public sealed partial class Match
{
    private readonly List<BuildingState> _buildings = new();
    private readonly Dictionary<EntityId, BuildingState> _buildingsById = new();
    private readonly EntityId[] _startingHqs = new EntityId[SideIds.All.Count];
    private readonly List<NavObstacle> _terrainObstacles = new();
    private bool _removalsPending;

    /// <summary>The Robots and sight the match still asks the game for; null sees no Robots and everywhere.</summary>
    public IInterimNodeQueries? NodeQueries { get; set; }

    /// <summary>Every building and Construction site in entity-id order; destroyed ones stay until <see cref="ApplyBuildingRemovals"/>.</summary>
    public IReadOnlyList<BuildingState> Buildings => _buildings;

    public bool TryGetBuilding(EntityId id, out BuildingState building)
    {
        return _buildingsById.TryGetValue(id, out building!);
    }

    public BuildingState GetBuilding(EntityId id)
    {
        return _buildingsById.TryGetValue(id, out BuildingState? building)
            ? building
            : throw new KeyNotFoundException($"The match has no building {id}.");
    }

    /// <summary>The HQ <paramref name="side"/> started with; <see cref="EntityId.None"/> when it has none.</summary>
    public EntityId StartingHqOf(SideId side) => _startingHqs[(int)side];

    /// <summary>
    /// Adds a building of <paramref name="definition"/> outright, finished or as a fresh Construction
    /// site: a Side's first HQ becomes its starting HQ. The match places the Map's HQs itself; the
    /// game adds HQs of a match without a Map, and tests stage buildings with it.
    /// </summary>
    public EntityId AddBuilding(SideId side, DefinitionId definition, Vector3 position, float yaw = 0f, bool underConstruction = false)
    {
        BuildingState building = CreateBuilding(side, Definitions.GetBuilding(definition), position, yaw, underConstruction);
        Pathfinder.ApplyChanges();
        return building.Id;
    }

    /// <summary>Lists a static obstacle added after the Map was made (tests stage them) so placement avoids it.</summary>
    public void AddTerrainObstacle(NavObstacle obstacle) => _terrainObstacles.Add(obstacle);

    /// <summary>
    /// Whether <paramref name="side"/> could place <paramref name="definition"/> at
    /// <paramref name="center"/> now, without changing anything. Checks in order: building limit,
    /// Map outline, Ramps and level ground, sight, Robots, buildings, Deposits, static obstacles,
    /// walkable ground, then Goods.
    /// </summary>
    public PlacementCheck CheckPlacement(SideId side, DefinitionId definition, Vector3 center)
    {
        Vector3 position = new(center.X, 0f, center.Z);
        MapTerrain? terrain = Map?.Terrain;
        if (terrain != null)
        {
            position = terrain.OnGround(position);
        }

        return new PlacementCheck(Reject(side, definition, position), position);
    }

    /// <summary>Starts a Construction site when <see cref="CheckPlacement"/> accepts it, charging its cost to the Side's Goods there.</summary>
    public OrderOutcome PlaceBuilding(PlaceBuildingOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);
        PlacementCheck check = CheckPlacement(order.Side, order.Definition, order.Center);
        if (!check.IsValid)
        {
            return new OrderOutcome(order.Tag, check.Rejection, EntityId.None);
        }

        BuildingRecord record = Definitions.GetBuilding(order.Definition);
        if (!Goods.TryCharge(order.Side, GoodsContext.At(check.Position), GoodAmounts.From(record.Cost)))
        {
            return new OrderOutcome(order.Tag, PlacementRejection.InsufficientResources, EntityId.None);
        }

        BuildingState site = CreateBuilding(order.Side, record, check.Position, 0f, underConstruction: true);
        Pathfinder.ApplyChanges();
        return new OrderOutcome(order.Tag, PlacementRejection.None, site.Id);
    }

    /// <summary>Assigns Robot <paramref name="robot"/> to build <paramref name="site"/>; false when it isn't a live Construction site.</summary>
    public bool AssignBuilder(EntityId site, EntityId robot)
    {
        return _buildingsById.TryGetValue(site, out BuildingState? building) && building.AddBuilder(robot);
    }

    /// <summary>Takes Robot <paramref name="robot"/> off <paramref name="site"/>; the progress stays (ADR 0003).</summary>
    public bool ReleaseBuilder(EntityId site, EntityId robot)
    {
        return _buildingsById.TryGetValue(site, out BuildingState? building) && building.RemoveBuilder(robot);
    }

    /// <summary>
    /// Deals <paramref name="amount"/> damage to building <paramref name="id"/> at once and opens its
    /// under-attack window. True when the hit destroyed it: its footprint leaves the navmesh at the
    /// next <see cref="ApplyBuildingRemovals"/>.
    /// </summary>
    public bool DamageBuilding(EntityId id, int amount)
    {
        if (!_buildingsById.TryGetValue(id, out BuildingState? building)
            || !building.TakeDamage(amount, Definitions.Rules.RemovalUnderAttackSeconds))
        {
            return false;
        }

        ReleaseFootprint(building);
        return true;
    }

    /// <summary>
    /// Starts taking building <paramref name="id"/> apart over a share of its construction time (a
    /// Construction site: of its progress). A site with no progress is removed at once with its full
    /// cost back. The game checks the Deconstruct is allowed first. True when the building was removed now.
    /// </summary>
    public bool BeginDeconstruct(EntityId id)
    {
        if (!_buildingsById.TryGetValue(id, out BuildingState? building) || building.IsDeconstructing || !building.IsAlive)
        {
            return false;
        }

        MatchRulesRecord rules = Definitions.Rules;
        if (building.IsUnderConstruction && building.ConstructionElapsed <= 0f)
        {
            Refund(building, 1f);
            Remove(building);
            return true;
        }

        float full = SimMath.Max(0f, Definitions.GetBuilding(building.Definition).ConstructionSeconds);
        float duration = (building.IsUnderConstruction ? building.ConstructionElapsed : full) * rules.DeconstructDurationFraction;
        building.StartDeconstruct(duration);
        if (duration > 0f)
        {
            return false;
        }

        CompleteDeconstruct(building);
        return true;
    }

    /// <summary>Stops a running Deconstruct at no cost; false when none was running.</summary>
    public bool CancelDeconstruct(EntityId id)
    {
        return _buildingsById.TryGetValue(id, out BuildingState? building) && building.CancelDeconstruct();
    }

    /// <summary>
    /// Runs one tick of <paramref name="side"/>'s buildings in entity-id order: Deconstruct, then
    /// construction, then recovery, then <paramref name="afterEach"/> (the game's Turret and factory
    /// parts) for each building still standing. <paramref name="matchEnded"/> stops progress and
    /// recovery (until the match result moves in, #19).
    /// </summary>
    public void TickBuildingsOf(SideId side, bool matchEnded, Action<BuildingState>? afterEach = null)
    {
        float tickSeconds = TickRate.TickSeconds;
        MatchRulesRecord rules = Definitions.Rules;
        // Ticking may add buildings (a factory part never does today); walk a copy of the ids.
        foreach (EntityId id in BuildingIdsOf(side))
        {
            BuildingState building = _buildingsById[id];
            if (!building.IsAlive)
            {
                continue;
            }

            if (building.AdvanceDeconstruct(tickSeconds, matchEnded))
            {
                CompleteDeconstruct(building);
            }

            if (!building.IsAlive)
            {
                afterEach?.Invoke(building);
                continue;
            }

            if (!matchEnded && building.IsUnderConstruction && !building.IsDeconstructing)
            {
                building.AdvanceConstruction(tickSeconds, CountActiveBuilders(building), rules);
            }

            if (!matchEnded)
            {
                building.AdvanceRecovery(tickSeconds, rules);
            }

            afterEach?.Invoke(building);
        }
    }

    /// <summary>
    /// Drops destroyed and removed buildings from <see cref="Buildings"/> and applies the navmesh
    /// changes their footprints made, once. The game calls it at the end of the building phase,
    /// and right after a building goes outside a tick.
    /// </summary>
    public void ApplyBuildingRemovals()
    {
        if (!_removalsPending)
        {
            return;
        }

        _removalsPending = false;
        for (int i = _buildings.Count - 1; i >= 0; i--)
        {
            BuildingState building = _buildings[i];
            if (!building.IsAlive)
            {
                _buildings.RemoveAt(i);
                _buildingsById.Remove(building.Id);
            }
        }

        Pathfinder.ApplyChanges();
    }

    /// <summary>The number of finished, live HQs <paramref name="side"/> has: a Side with none is Defeated.</summary>
    public int CountFinishedHqs(SideId side)
    {
        int count = 0;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.IsAlive && !building.IsUnderConstruction && IsHq(building))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>The navmesh obstacles of every live building, by entity id: what a keyframe restore puts back.</summary>
    public IEnumerable<KeyValuePair<int, NavObstacle>> BuildingObstacles()
    {
        foreach (BuildingState building in _buildings)
        {
            if (building.IsAlive)
            {
                yield return new KeyValuePair<int, NavObstacle>(building.Id.Value, building.Obstacle);
            }
        }
    }

    /// <summary>Puts every live building's footprint, and only those, into the pathfinder under its id (after a restore).</summary>
    private void SyncBuildingObstacles()
    {
        List<int> stale = new();
        foreach (int key in Pathfinder.Obstacles.Keys)
        {
            // Positive keys are entity ids; the game keys its own footprints below zero.
            if (key > 0 && !(_buildingsById.TryGetValue(new EntityId(key), out BuildingState? building) && building.IsAlive))
            {
                stale.Add(key);
            }
        }

        foreach (int key in stale)
        {
            Pathfinder.RemoveObstacle(key);
        }

        foreach (BuildingState building in _buildings)
        {
            if (building.IsAlive
                && (!Pathfinder.Obstacles.TryGetValue(building.Id.Value, out NavObstacle current) || current != building.Obstacle))
            {
                Pathfinder.SetObstacle(building.Id.Value, building.Obstacle);
            }
        }

        Pathfinder.ApplyChanges();
    }

    private bool IsHq(BuildingState building) => Definitions.GetBuilding(building.Definition).IsHq;

    private List<EntityId> BuildingIdsOf(SideId side)
    {
        List<EntityId> ids = new();
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side)
            {
                ids.Add(building.Id);
            }
        }

        return ids;
    }

    private int CountActiveBuilders(BuildingState site)
    {
        if (NodeQueries == null)
        {
            return site.Builders.Count;
        }

        int active = 0;
        foreach (EntityId robot in site.Builders)
        {
            if (NodeQueries.IsActivelyBuilding(robot, site.Id))
            {
                active++;
            }
        }

        return active;
    }

    private BuildingState CreateBuilding(SideId side, BuildingRecord record, Vector3 position, float yaw, bool underConstruction)
    {
        BuildingState building = new(AllocateId(), side, record, position, yaw, underConstruction);
        _buildings.Add(building);
        _buildingsById.Add(building.Id, building);
        if (record.IsHq && _startingHqs[(int)side].IsNone)
        {
            _startingHqs[(int)side] = building.Id;
        }

        Pathfinder.SetObstacle(building.Id.Value, building.Obstacle);
        return building;
    }

    private void CompleteDeconstruct(BuildingState building)
    {
        Refund(building, Definitions.Rules.DeconstructRefundFraction);
        Remove(building);
    }

    private void Remove(BuildingState building)
    {
        building.MarkRemoved();
        ReleaseFootprint(building);
    }

    private void ReleaseFootprint(BuildingState building)
    {
        Pathfinder.RemoveObstacle(building.Id.Value);
        _removalsPending = true;
    }

    /// <summary>Puts <paramref name="fraction"/> of the building's cost, each Good rounded down, back into its Side's Goods there.</summary>
    private void Refund(BuildingState building, float fraction)
    {
        GoodAmounts cost = GoodAmounts.From(Definitions.GetBuilding(building.Definition).Cost);
        GoodAmounts refund = new(
            RoundDown(cost.Wood * fraction),
            RoundDown(cost.Ore * fraction),
            RoundDown(cost.Crystal * fraction),
            RoundDown(cost.Metal * fraction),
            RoundDown(cost.Ammo * fraction));

        Goods.Deposit(building.Side, new GoodsContext(building.Id, building.Position), refund);
    }

    private static int RoundDown(float value) => (int)SimMath.Floor(value);

    private PlacementRejection Reject(SideId side, DefinitionId definition, Vector3 position)
    {
        BuildingRecord? record = null;
        foreach (BuildingRecord candidate in Definitions.Buildings)
        {
            if (candidate.Id == definition)
            {
                record = candidate;
                break;
            }
        }

        if (record == null || !record.Buildable)
        {
            return PlacementRejection.InvalidBuildingType;
        }

        if (record.MaxPerSide > 0 && CountLive(side, definition) >= record.MaxPerSide)
        {
            return PlacementRejection.BuildingLimitReached;
        }

        MatchRulesRecord rules = Definitions.Rules;
        float halfX = record.FootprintWidth * 0.5f;
        float halfZ = record.FootprintDepth * 0.5f;
        MapTerrain? terrain = Map?.Terrain;
        float margin = rules.PlacementBoundsMargin;
        if (terrain != null && !terrain.IsAreaWalkable(position, halfX + margin, halfZ + margin))
        {
            return PlacementRejection.OutOfBounds;
        }

        if (terrain != null)
        {
            if (terrain.IsNearRamp(position, halfX, halfZ, Settings.RampBuildClearance))
            {
                return PlacementRejection.NearRamp;
            }

            if (!terrain.IsLevelArea(position, halfX, halfZ))
            {
                return PlacementRejection.UnbuildableGround;
            }
        }

        // Sight before anything that could reveal what the fog hides.
        if (NodeQueries != null && !NodeQueries.IsFootprintVisible(side, position, halfX, halfZ))
        {
            return PlacementRejection.InFogOfWar;
        }

        if (NodeQueries != null && NodeQueries.AnyRobotIn(position, halfX, halfZ, rules.PlacementRobotClearancePadding))
        {
            return PlacementRejection.BlockedByRobot;
        }

        if (OverlapsBuilding(position, halfX, halfZ, rules.PlacementBuildingClearancePadding))
        {
            return PlacementRejection.BlockedByBuilding;
        }

        if (OverlapsDeposit(position, halfX, halfZ, rules.PlacementDepositClearancePadding))
        {
            return PlacementRejection.BlockedByDeposit;
        }

        if (OverlapsStaticObstacle(position, halfX + rules.PlacementObstacleClearancePadding, halfZ + rules.PlacementObstacleClearancePadding))
        {
            return PlacementRejection.BlockedByObstacle;
        }

        if (!IsBuildableGround(position, halfX, halfZ))
        {
            return PlacementRejection.UnbuildableGround;
        }

        return Goods.CanAfford(side, GoodsContext.At(position), GoodAmounts.From(record.Cost))
            ? PlacementRejection.None
            : PlacementRejection.InsufficientResources;
    }

    private int CountLive(SideId side, DefinitionId definition)
    {
        int count = 0;
        foreach (BuildingState building in _buildings)
        {
            if (building.Side == side && building.Definition == definition && building.IsAlive)
            {
                count++;
            }
        }

        return count;
    }

    private bool OverlapsBuilding(Vector3 center, float halfX, float halfZ, float padding)
    {
        foreach (BuildingState building in _buildings)
        {
            if (building.IsAlive
                && SimMath.Abs(center.X - building.Position.X) < halfX + building.Footprint.X * 0.5f + padding
                && SimMath.Abs(center.Z - building.Position.Z) < halfZ + building.Footprint.Y * 0.5f + padding)
            {
                return true;
            }
        }

        return false;
    }

    private bool OverlapsDeposit(Vector3 center, float halfX, float halfZ, float padding)
    {
        Vector2 footprint = Settings.DepositFootprint;
        foreach (DepositState deposit in _deposits)
        {
            if (!deposit.IsDepleted
                && SimMath.Abs(center.X - deposit.Position.X) < halfX + footprint.X * 0.5f + padding
                && SimMath.Abs(center.Z - deposit.Position.Z) < halfZ + footprint.Y * 0.5f + padding)
            {
                return true;
            }
        }

        return false;
    }

    private bool OverlapsStaticObstacle(Vector3 center, float reachX, float reachZ)
    {
        if (Map != null)
        {
            foreach (GeneratedObstacle obstacle in Map.Obstacles)
            {
                if (Overlaps(new NavObstacle(obstacle.GroundCenter, new Vector2(obstacle.Size.X, obstacle.Size.Z)), center, reachX, reachZ))
                {
                    return true;
                }
            }
        }

        foreach (NavObstacle obstacle in _terrainObstacles)
        {
            if (Overlaps(obstacle, center, reachX, reachZ))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Overlaps(NavObstacle obstacle, Vector3 center, float reachX, float reachZ)
    {
        float minX = float.MaxValue;
        float maxX = float.MinValue;
        float minZ = float.MaxValue;
        float maxZ = float.MinValue;
        foreach (Vector2 corner in obstacle.Corners())
        {
            minX = SimMath.Min(minX, corner.X);
            maxX = SimMath.Max(maxX, corner.X);
            minZ = SimMath.Min(minZ, corner.Y);
            maxZ = SimMath.Max(maxZ, corner.Y);
        }

        return center.X + reachX > minX && center.X - reachX < maxX
            && center.Z + reachZ > minZ && center.Z - reachZ < maxZ;
    }

    /// <summary>True when the centre and four inset corners of the footprint lie on the navmesh.</summary>
    private bool IsBuildableGround(Vector3 center, float halfX, float halfZ)
    {
        float insetX = SimMath.Max(0.1f, halfX - 0.15f);
        float insetZ = SimMath.Max(0.1f, halfZ - 0.15f);
        return IsOnNavMesh(center)
            && IsOnNavMesh(center + new Vector3(insetX, 0f, insetZ))
            && IsOnNavMesh(center + new Vector3(-insetX, 0f, insetZ))
            && IsOnNavMesh(center + new Vector3(insetX, 0f, -insetZ))
            && IsOnNavMesh(center + new Vector3(-insetX, 0f, -insetZ));
    }

    private bool IsOnNavMesh(Vector3 point)
    {
        if (!Pathfinder.TryFindNearestPoint(point, out Vector3 hit) || SimMath.Abs(hit.Y - point.Y) > 0.75f)
        {
            return false;
        }

        float dx = hit.X - point.X;
        float dz = hit.Z - point.Z;
        return dx * dx + dz * dz <= 0.45f * 0.45f;
    }

    private void SpawnHqs(GeneratedMap map)
    {
        BuildingRecord? hq = null;
        foreach (BuildingRecord record in Definitions.Buildings)
        {
            if (record.IsHq)
            {
                hq = record;
                break;
            }
        }

        if (hq == null)
        {
            return;
        }

        IReadOnlyList<SideId> sides = MatchFormats.Sides(Settings.Format);
        for (int i = 0; i < sides.Count && i < map.HqCount; i++)
        {
            Vector3 position = i switch
            {
                0 => map.PlayerHq,
                1 => map.OrangeHq,
                _ => map.ExtraHqs[i - 2],
            };
            CreateBuilding(sides[i], hq, position, 0f, underConstruction: false);
        }

        Pathfinder.ApplyChanges();
    }

    private void WalkBuildings(IStateWalker walker)
    {
        for (int i = 0; i < _startingHqs.Length; i++)
        {
            int hq = _startingHqs[i].Value;
            walker.Walk(ref hq);
            _startingHqs[i] = new EntityId(hq);
        }

        int count = _buildings.Count;
        walker.Walk(ref count);
        if (walker.IsReading)
        {
            _buildings.Clear();
            _buildingsById.Clear();
            for (int i = 0; i < count; i++)
            {
                BuildingState building = new();
                building.Walk(walker);
                _buildings.Add(building);
                _buildingsById.Add(building.Id, building);
            }

            _removalsPending = false;
            SyncBuildingObstacles();
            return;
        }

        foreach (BuildingState building in _buildings)
        {
            building.Walk(walker);
        }
    }
}
