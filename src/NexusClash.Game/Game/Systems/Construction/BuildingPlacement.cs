using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.FogOfWar;
using NexusClash.Systems.Goods;
using NexusClash.World;

namespace NexusClash.Systems.Construction;

/// <summary>Reason a candidate building placement failed validation.</summary>
public enum PlacementFailureReason
{
    None = 0,
    InvalidBuildingType = 1,
    OutOfBounds = 2,
    BlockedByRobot = 3,
    BlockedByBuilding = 4,
    BlockedByDeposit = 5,
    BlockedByObstacle = 6,
    UnbuildableGround = 7,
    InsufficientResources = 8,
    InFogOfWar = 9,
    NearRamp = 10,
    BuildingLimitReached = 11
}

/// <summary>Outcome of validating a building placement position, including failure reason and user-facing message.</summary>
public readonly struct PlacementValidationResult
{
    public readonly bool IsValid;
    public readonly PlacementFailureReason Reason;
    public readonly string Message;
    public readonly Vector3 PlacementPosition;

    public PlacementValidationResult(bool isValid, PlacementFailureReason reason, string message, Vector3 placementPosition)
    {
        IsValid = isValid;
        Reason = reason;
        Message = message;
        PlacementPosition = placementPosition;
    }
}

/// <summary>
/// Shared building placement validation and construction start used by both the human player and the Bot.
/// Ported 1:1 from Unity's BuildingPlacementService.
/// </summary>
public static class BuildingPlacementService
{
    public static PlacementValidationResult ValidatePlacement(
        SideId side,
        BuildingType type,
        Vector3 worldPosition,
        MatchController? match = null)
    {
        MatchController? controller = match ?? MatchController.FindFor(null);
        Vector3 pos = new(worldPosition.X, 0f, worldPosition.Z);
        MapTerrain? terrain = controller?.Map?.Terrain;
        if (terrain != null)
        {
            pos = terrain.OnGround(pos.ToNumerics()).ToGodot();
        }

        if (Array.IndexOf(BuildingCatalog.BuildableTypes, type) < 0)
        {
            return new PlacementValidationResult(false, PlacementFailureReason.InvalidBuildingType, $"Cannot build {BuildingCatalog.GetDisplayName(type)}", pos);
        }

        if (controller == null || controller.Config == null)
        {
            return new PlacementValidationResult(false, PlacementFailureReason.UnbuildableGround, "Match not initialized", pos);
        }

        if (controller.HasMatchEnded)
        {
            return new PlacementValidationResult(false, PlacementFailureReason.InvalidBuildingType, "Match has ended", pos);
        }

        if (IsAtBuildingLimit(controller, side, type, out string limitMessage))
        {
            return new PlacementValidationResult(false, PlacementFailureReason.BuildingLimitReached, limitMessage, pos);
        }

        MatchConfig config = controller.Config;
        Vector2 footprint = config.GetBuildingFootprint(type);
        float halfX = footprint.X * 0.5f;
        float halfZ = footprint.Y * 0.5f;

        // 1. Playable bounds: the footprint plus a margin must lie inside the Map outline.
        float margin = config.PlacementBoundsMargin;
        if (!controller.IsAreaInsideMap(pos, halfX + margin, halfZ + margin))
        {
            return new PlacementValidationResult(false, PlacementFailureReason.OutOfBounds, "Outside playable bounds", pos);
        }

        // 1b. Elevation: never on or within RampBuildClearance of a Ramp, never across a Cliff.
        if (terrain != null)
        {
            float rampClearance = config.MapGeneration.RampBuildClearance;
            if (terrain.IsNearRamp(pos.ToNumerics(), halfX, halfZ, rampClearance))
            {
                return new PlacementValidationResult(false, PlacementFailureReason.NearRamp, "Too close to a Ramp", pos);
            }

            if (!terrain.IsLevelArea(pos.ToNumerics(), halfX, halfZ))
            {
                return new PlacementValidationResult(false, PlacementFailureReason.UnbuildableGround, "Ground isn't level", pos);
            }
        }

        // 2. Current friendly sight across the footprint (checked before entity/Deposit/terrain
        // checks so hovering a ghost in fog cannot leak hidden enemies or Deposits).
        if (!IsFootprintVisibleToSide(controller, side, pos, halfX, halfZ))
        {
            return new PlacementValidationResult(false, PlacementFailureReason.InFogOfWar, "In fog of war", pos);
        }

        // 3. Overlapping Robots (both sides)
        if (OverlapsAnyRobot(controller, pos, halfX, halfZ, config.PlacementRobotClearancePadding))
        {
            return new PlacementValidationResult(false, PlacementFailureReason.BlockedByRobot, "Blocked by Robot", pos);
        }

        // 4. Overlapping Buildings and Construction sites (both sides)
        if (OverlapsAnyBuilding(controller, pos, halfX, halfZ, config.PlacementBuildingClearancePadding))
        {
            return new PlacementValidationResult(false, PlacementFailureReason.BlockedByBuilding, "Blocked by building", pos);
        }

        // 5. Overlapping Deposits
        if (OverlapsAnyDeposit(controller, pos, halfX, halfZ, config.PlacementDepositClearancePadding))
        {
            return new PlacementValidationResult(false, PlacementFailureReason.BlockedByDeposit, "Blocked by Deposit", pos);
        }

        // 6. Overlapping static terrain obstacles
        if (OverlapsStaticObstacle(controller, pos, halfX, halfZ, config.PlacementObstacleClearancePadding))
        {
            return new PlacementValidationResult(false, PlacementFailureReason.BlockedByObstacle, "Blocked by terrain", pos);
        }

        // 7. Buildable ground on baked walkable NavMesh
        if (!IsBuildableNavMeshGround(controller, pos, halfX, halfZ))
        {
            return new PlacementValidationResult(false, PlacementFailureReason.UnbuildableGround, "Unbuildable ground", pos);
        }

        // 8. Stockpile affordability
        GoodAmounts cost = config.GetBuildingCost(type);
        Stockpile? stockpile = controller.GetStockpile(side);
        if (stockpile == null || !stockpile.CanAfford(cost))
        {
            string reason = FormatCostShortage(cost, stockpile);
            return new PlacementValidationResult(false, PlacementFailureReason.InsufficientResources, reason, pos);
        }

        return new PlacementValidationResult(true, PlacementFailureReason.None, string.Empty, pos);
    }

    public static bool TryPlaceBuilding(
        SideId side,
        BuildingType type,
        Vector3 worldPosition,
        [NotNullWhen(true)] out Building? placedBuilding,
        out PlacementValidationResult validation,
        MatchController? match = null)
    {
        placedBuilding = null;
        MatchController? controller = match ?? MatchController.FindFor(null);
        controller?.RecordOrder(MatchOrder.PlaceBuilding(side, type, worldPosition));
        validation = ValidatePlacement(side, type, worldPosition, controller);

        if (!validation.IsValid || controller == null || controller.Config == null)
        {
            return false;
        }

        MatchConfig config = controller.Config;
        GoodAmounts cost = config.GetBuildingCost(type);
        Stockpile? stockpile = controller.GetStockpile(side);

        if (stockpile == null || !stockpile.TrySpend(cost))
        {
            validation = new PlacementValidationResult(
                false,
                PlacementFailureReason.InsufficientResources,
                FormatCostShortage(cost, stockpile),
                validation.PlacementPosition);
            return false;
        }

        Node container = controller.BuildingsContainer ?? (Node)controller;
        Building building = ArenaBuilder.CreateBuildingNode(
            $"{side}_{type}",
            validation.PlacementPosition,
            side,
            type,
            config,
            container,
            startUnderConstruction: true);

        controller.RegisterBuilding(building);
        controller.RebakeNavigationSync();

        placedBuilding = building;
        return true;
    }

    private static bool IsFootprintVisibleToSide(
        MatchController controller,
        SideId side,
        Vector3 center,
        float halfX,
        float halfZ)
    {
        FogOfWarSystem? fog = controller != null ? controller.FogOfWar : null;
        if (fog == null || !fog.IsInitialized)
        {
            return true;
        }

        float insetX = Mathf.Max(0.1f, halfX - 0.15f);
        float insetZ = Mathf.Max(0.1f, halfZ - 0.15f);

        if (!fog.IsPositionVisibleTo(side, center))
        {
            return false;
        }

        if (!fog.IsPositionVisibleTo(side, center + new Vector3(insetX, 0f, insetZ)))
        {
            return false;
        }

        if (!fog.IsPositionVisibleTo(side, center + new Vector3(-insetX, 0f, insetZ)))
        {
            return false;
        }

        if (!fog.IsPositionVisibleTo(side, center + new Vector3(insetX, 0f, -insetZ)))
        {
            return false;
        }

        if (!fog.IsPositionVisibleTo(side, center + new Vector3(-insetX, 0f, -insetZ)))
        {
            return false;
        }

        return true;
    }

    private static bool OverlapsAnyRobot(MatchController controller, Vector3 center, float halfX, float halfZ, float padding)
    {
        foreach (SideId side in controller.Sides)
        {
            if (OverlapsSideRobots(controller.GetRobots(side), center, halfX, halfZ, padding))
            {
                return true;
            }
        }

        return false;
    }

    private static bool OverlapsSideRobots(IReadOnlyList<Robot> robots, Vector3 center, float halfX, float halfZ, float padding)
    {
        if (robots == null)
        {
            return false;
        }

        for (int i = 0; i < robots.Count; i++)
        {
            Robot robot = robots[i];
            if (robot == null || !GodotObject.IsInstanceValid(robot) || !robot.IsAlive)
            {
                continue;
            }

            float radius = robot.Mover != null && robot.Mover.Agent != null
                ? robot.Mover.Agent.Radius
                : 0.45f;
            float r = radius + padding;

            Vector3 rPos = robot.IsInsideTree() ? robot.GlobalPosition : robot.Position;
            float closestX = Mathf.Clamp(rPos.X, center.X - halfX, center.X + halfX);
            float closestZ = Mathf.Clamp(rPos.Z, center.Z - halfZ, center.Z + halfZ);

            float dx = rPos.X - closestX;
            float dz = rPos.Z - closestZ;
            if ((dx * dx + dz * dz) <= r * r)
            {
                return true;
            }
        }

        return false;
    }

    private static bool OverlapsAnyBuilding(MatchController controller, Vector3 center, float halfX, float halfZ, float padding)
    {
        foreach (SideId side in controller.Sides)
        {
            if (OverlapsSideBuildings(controller.GetBuildings(side), center, halfX, halfZ, padding))
            {
                return true;
            }
        }

        return false;
    }

    private static bool OverlapsSideBuildings(IReadOnlyList<Building> buildings, Vector3 center, float halfX, float halfZ, float padding)
    {
        if (buildings == null)
        {
            return false;
        }

        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b == null || !GodotObject.IsInstanceValid(b) || !b.IsAlive)
            {
                continue;
            }

            Vector3 bPos = b.IsInsideTree() ? b.GlobalPosition : b.Position;
            float bHalfX = b.FootprintSize.X * 0.5f;
            float bHalfZ = b.FootprintSize.Y * 0.5f;

            if (Mathf.Abs(center.X - bPos.X) < (halfX + bHalfX + padding)
                && Mathf.Abs(center.Z - bPos.Z) < (halfZ + bHalfZ + padding))
            {
                return true;
            }
        }

        return false;
    }

    private static bool OverlapsAnyDeposit(MatchController controller, Vector3 center, float halfX, float halfZ, float padding)
    {
        IReadOnlyList<Deposit> deposits = controller.Deposits;
        if (deposits == null)
        {
            return false;
        }

        for (int i = 0; i < deposits.Count; i++)
        {
            Deposit d = deposits[i];
            if (d == null || !GodotObject.IsInstanceValid(d) || d.IsDepleted || !d.Visible)
            {
                continue;
            }

            Vector3 dPos = d.IsInsideTree() ? d.GlobalPosition : d.Position;
            float dHalfX = d.FootprintSize.X * 0.5f;
            float dHalfZ = d.FootprintSize.Y * 0.5f;

            if (Mathf.Abs(center.X - dPos.X) < (halfX + dHalfX + padding)
                && Mathf.Abs(center.Z - dPos.Z) < (halfZ + dHalfZ + padding))
            {
                return true;
            }
        }

        return false;
    }

    private static bool OverlapsStaticObstacle(MatchController controller, Vector3 center, float halfX, float halfZ, float padding)
    {
        World3D? world = controller.NavigationRegion?.GetWorld3D() ?? controller.BuildingsContainer?.GetWorld3D();
        PhysicsDirectSpaceState3D? spaceState = world?.DirectSpaceState;
        if (spaceState == null)
        {
            return false;
        }

        BoxShape3D boxShape = new()
        {
            Size = new Vector3((halfX + padding) * 2f, 2.3f, (halfZ + padding) * 2f)
        };

        PhysicsShapeQueryParameters3D query = new()
        {
            Shape = boxShape,
            Transform = new Transform3D(Basis.Identity, new Vector3(center.X, center.Y + 1.4f, center.Z)),
            CollideWithBodies = true,
            CollideWithAreas = false
        };

        Godot.Collections.Array<Godot.Collections.Dictionary> hits = spaceState.IntersectShape(query, maxResults: 32);
        for (int i = 0; i < hits.Count; i++)
        {
            var col = hits[i]["collider"].AsGodotObject() as Node;
            if (col == null || !GodotObject.IsInstanceValid(col))
            {
                continue;
            }

            // Ground surface sits below y = 0; skip it and known dynamic entities already checked above.
            if (col.Name == "Ground" || col is NavigationRegion3D)
            {
                continue;
            }

            if (HasAncestor<Robot>(col) || HasAncestor<Building>(col) || HasAncestor<Deposit>(col))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private static bool IsBuildableNavMeshGround(MatchController controller, Vector3 center, float halfX, float halfZ)
    {
        NavigationRegion3D? navRegion = controller.NavigationRegion;
        if (navRegion == null || !GodotObject.IsInstanceValid(navRegion) || !navRegion.IsInsideTree())
        {
            return false;
        }

        Rid mapRid = navRegion.GetNavigationMap();
        if (!mapRid.IsValid)
        {
            return false;
        }

        float insetX = Mathf.Max(0.1f, halfX - 0.15f);
        float insetZ = Mathf.Max(0.1f, halfZ - 0.15f);

        if (!IsPointOnWalkableNavMesh(mapRid, center))
        {
            return false;
        }

        if (!IsPointOnWalkableNavMesh(mapRid, center + new Vector3(insetX, 0f, insetZ)))
        {
            return false;
        }

        if (!IsPointOnWalkableNavMesh(mapRid, center + new Vector3(-insetX, 0f, insetZ)))
        {
            return false;
        }

        if (!IsPointOnWalkableNavMesh(mapRid, center + new Vector3(insetX, 0f, -insetZ)))
        {
            return false;
        }

        if (!IsPointOnWalkableNavMesh(mapRid, center + new Vector3(-insetX, 0f, -insetZ)))
        {
            return false;
        }

        return true;
    }

    private static bool IsPointOnWalkableNavMesh(Rid mapRid, Vector3 point)
    {
        Vector3 hit = NavigationServer3D.MapGetClosestPoint(mapRid, point);
        float dy = Mathf.Abs(hit.Y - point.Y);
        if (dy > 0.75f)
        {
            return false;
        }

        float dx = hit.X - point.X;
        float dz = hit.Z - point.Z;
        return (dx * dx + dz * dz) <= 0.45f * 0.45f;
    }

    private static bool HasAncestor<T>(Node node) where T : Node
    {
        Node? current = node;
        while (current != null)
        {
            if (current is T)
            {
                return true;
            }

            current = current.GetParent();
        }

        return false;
    }

    /// <summary>
    /// True when <paramref name="side"/> already has as many of <paramref name="type"/> (Construction
    /// sites included) as a Side may have, e.g. two HQs; <paramref name="message"/> says so.
    /// </summary>
    public static bool IsAtBuildingLimit(MatchController match, SideId side, BuildingType type, out string message)
    {
        message = string.Empty;
        int limit = BuildingCatalog.GetMaxPerSide(type);
        if (limit <= 0 || !match.IsInitialized)
        {
            return false;
        }

        int count = 0;
        foreach (Building building in match.GetBuildings(side))
        {
            if (building.Type == type && GodotObject.IsInstanceValid(building) && building.IsAlive)
            {
                count++;
            }
        }

        if (count < limit)
        {
            return false;
        }

        message = $"{BuildingCatalog.GetDisplayName(type)} limit reached ({limit})";
        return true;
    }

    private static string FormatCostShortage(GoodAmounts cost, Stockpile? stockpile)
    {
        if (stockpile == null)
        {
            return "No Stockpile";
        }

        // The missing amounts: "Need 12 more Ore", "Need 5 more Wood and 12 more Ore".
        string missing = GoodCatalog.FormatMissing(cost, stockpile.Amounts, "more ");
        return string.IsNullOrEmpty(missing) ? "Not enough goods" : $"Need {missing}";
    }
}
