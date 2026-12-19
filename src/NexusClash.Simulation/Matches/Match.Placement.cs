using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Building placement: the side-effect-free check the placement preview runs every frame. The
/// place-building order (<see cref="PlaceBuilding"/>) starts a Construction site when it accepts.
/// </summary>
public sealed partial class Match
{
    /// <summary>
    /// Whether <paramref name="side"/> could place <paramref name="definition"/> at
    /// <paramref name="center"/> now, as far as its Team knows, without changing anything. Checks in
    /// order: building limit, Map outline, Ramps and level ground, sight, Robots, buildings and
    /// Deposits the Side sees or remembers, the Map's static obstacles, then Goods. Every answer can
    /// be worked out from the Side's own MatchView (<see cref="PlacementPreview"/>), so it never
    /// depends on what the fog hides; the order itself is also refused when something hidden stands
    /// on the footprint (<see cref="CheckPhysicalRoom"/>).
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
        if (!Fog.IsFootprintVisible(side, position, halfX, halfZ))
        {
            return PlacementRejection.InFogOfWar;
        }

        // Only what the Side sees or knows of blocks by name: the clearance rings reach past the
        // footprint, and naming a hidden blocker there would reveal it.
        if (AnyRobotIn(position, halfX, halfZ, rules.PlacementRobotClearancePadding, id => Fog.IsVisibleTo(side, id)))
        {
            return PlacementRejection.BlockedByRobot;
        }

        if (OverlapsBuilding(position, halfX, halfZ, rules.PlacementBuildingClearancePadding, id => Fog.HasDiscovered(side, id))
            || OverlapsRememberedBuilding(side, position, halfX, halfZ, rules.PlacementBuildingClearancePadding))
        {
            return PlacementRejection.BlockedByBuilding;
        }

        if (OverlapsDeposit(position, halfX, halfZ, rules.PlacementDepositClearancePadding, id => KnowsDeposit(side, id)))
        {
            return PlacementRejection.BlockedByDeposit;
        }

        if (OverlapsStaticObstacle(position, halfX + rules.PlacementObstacleClearancePadding, halfZ + rules.PlacementObstacleClearancePadding))
        {
            return PlacementRejection.BlockedByObstacle;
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

    private bool OverlapsBuilding(Vector3 center, float halfX, float halfZ, float padding, System.Func<EntityId, bool> counts)
    {
        foreach (BuildingState building in _buildings)
        {
            if (building.IsAlive && counts(building.Id)
                && SimMath.Abs(center.X - building.Position.X) < halfX + building.Footprint.X * 0.5f + padding
                && SimMath.Abs(center.Z - building.Position.Z) < halfZ + building.Footprint.Y * 0.5f + padding)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when a building <paramref name="side"/>'s Team remembers but that is gone from the match overlaps the padded footprint.</summary>
    private bool OverlapsRememberedBuilding(SideId side, Vector3 center, float halfX, float halfZ, float padding)
    {
        if (!Fog.Enabled)
        {
            return false;
        }

        TeamFog team = Fog.TeamOf(side);
        foreach (EntityId id in team.DiscoveredBuildings)
        {
            if ((!_buildingsById.TryGetValue(id, out BuildingState? live) || !live.IsAlive)
                && team.TryGetRememberedBuilding(id, out RememberedBuilding memory)
                && SimMath.Abs(center.X - memory.Position.X) < halfX + memory.Footprint.X * 0.5f + padding
                && SimMath.Abs(center.Z - memory.Position.Z) < halfZ + memory.Footprint.Y * 0.5f + padding)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// What the place-building order checks after <see cref="CheckPlacement"/> accepts: nothing the
    /// Side doesn't know of stands on the footprint itself and the ground under it is on the navmesh.
    /// Something hidden there is answered as fog, the one reason that names no blocker.
    /// </summary>
    private PlacementRejection CheckPhysicalRoom(DefinitionId definition, Vector3 position)
    {
        BuildingRecord record = Definitions.GetBuilding(definition);
        float halfX = record.FootprintWidth * 0.5f;
        float halfZ = record.FootprintDepth * 0.5f;
        if (OverlapsBuilding(position, halfX, halfZ, 0f, _ => true) || OverlapsDeposit(position, halfX, halfZ, 0f, _ => true))
        {
            return PlacementRejection.InFogOfWar;
        }

        return IsBuildableGround(position, halfX, halfZ) ? PlacementRejection.None : PlacementRejection.UnbuildableGround;
    }

    private bool KnowsDeposit(SideId side, EntityId deposit) =>
        !Fog.Enabled || Fog.TeamOf(side).HasDiscoveredDeposit(deposit) || Fog.IsDepositVisible(side, deposit);

    private bool OverlapsDeposit(Vector3 center, float halfX, float halfZ, float padding, System.Func<EntityId, bool> counts)
    {
        Vector2 footprint = Settings.DepositFootprint;
        foreach (DepositState deposit in _deposits)
        {
            if (!deposit.IsDepleted && counts(deposit.Id)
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

        foreach (NavObstacle obstacle in _terrainObstacles.Values)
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
}
