using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Buildings;

/// <summary>
/// The placement check a viewer can run from its <see cref="MatchView"/> alone, for the preview
/// under the cursor where no match runs (a LAN Guest). It checks what the view knows as the match's
/// <see cref="Match.CheckPlacement"/> does, in the same order: building limit, Map outline, Ramps
/// and level ground, sight (the Team fog's Visible cells), the Robots, buildings and Deposits in
/// the view, the Map's Obstacles, then the Side's Goods. The match answers the same from the same
/// knowledge; only the order itself also checks what the view hides on the footprint and the navmesh.
/// </summary>
public static class PlacementPreview
{
    /// <summary>Whether the view's Side could place <paramref name="definition"/> at <paramref name="center"/>, as far as <paramref name="view"/> tells.</summary>
    public static PlacementCheck Check(
        MatchView view, MatchDefinitions definitions, MatchStartSettings settings, SideId side, DefinitionId definition, Vector3 center)
    {
        System.ArgumentNullException.ThrowIfNull(view);
        System.ArgumentNullException.ThrowIfNull(definitions);
        System.ArgumentNullException.ThrowIfNull(settings);
        MapTerrain? terrain = settings.Map?.Terrain;
        Vector3 position = new(center.X, 0f, center.Z);
        if (terrain != null)
        {
            position = terrain.OnGround(position);
        }

        return new PlacementCheck(Reject(view, definitions, settings, side, definition, position), position);
    }

    private static PlacementRejection Reject(
        MatchView view, MatchDefinitions definitions, MatchStartSettings settings, SideId side, DefinitionId definition, Vector3 position)
    {
        BuildingRecord? record = null;
        foreach (BuildingRecord candidate in definitions.Buildings)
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

        if (record.MaxPerSide > 0 && CountOwn(view, side, definition) >= record.MaxPerSide)
        {
            return PlacementRejection.BuildingLimitReached;
        }

        MatchRulesRecord rules = definitions.Rules;
        float halfX = record.FootprintWidth * 0.5f;
        float halfZ = record.FootprintDepth * 0.5f;
        MapTerrain? terrain = settings.Map?.Terrain;
        float margin = rules.PlacementBoundsMargin;
        if (terrain != null && !terrain.IsAreaWalkable(position, halfX + margin, halfZ + margin))
        {
            return PlacementRejection.OutOfBounds;
        }

        if (terrain != null)
        {
            if (terrain.IsNearRamp(position, halfX, halfZ, settings.RampBuildClearance))
            {
                return PlacementRejection.NearRamp;
            }

            if (!terrain.IsLevelArea(position, halfX, halfZ))
            {
                return PlacementRejection.UnbuildableGround;
            }
        }

        if (!IsFootprintVisible(view, settings, position, halfX, halfZ))
        {
            return PlacementRejection.InFogOfWar;
        }

        foreach (RobotView robot in view.Robots)
        {
            float r = definitions.GetRobot(robot.Definition).Radius + rules.PlacementRobotClearancePadding;
            float dx = robot.Position.X - SimMath.Clamp(robot.Position.X, position.X - halfX, position.X + halfX);
            float dz = robot.Position.Z - SimMath.Clamp(robot.Position.Z, position.Z - halfZ, position.Z + halfZ);
            if ((dx * dx) + (dz * dz) <= r * r)
            {
                return PlacementRejection.BlockedByRobot;
            }
        }

        float padding = rules.PlacementBuildingClearancePadding;
        foreach (BuildingView building in view.Buildings)
        {
            if (SimMath.Abs(position.X - building.Position.X) < halfX + building.Footprint.X * 0.5f + padding
                && SimMath.Abs(position.Z - building.Position.Z) < halfZ + building.Footprint.Y * 0.5f + padding)
            {
                return PlacementRejection.BlockedByBuilding;
            }
        }

        Vector2 depositFootprint = settings.DepositFootprint;
        padding = rules.PlacementDepositClearancePadding;
        foreach (DepositView deposit in view.Deposits)
        {
            if (!deposit.IsDepleted
                && SimMath.Abs(position.X - deposit.Position.X) < halfX + depositFootprint.X * 0.5f + padding
                && SimMath.Abs(position.Z - deposit.Position.Z) < halfZ + depositFootprint.Y * 0.5f + padding)
            {
                return PlacementRejection.BlockedByDeposit;
            }
        }

        if (settings.Map != null)
        {
            float reachX = halfX + rules.PlacementObstacleClearancePadding;
            float reachZ = halfZ + rules.PlacementObstacleClearancePadding;
            foreach (GeneratedObstacle obstacle in settings.Map.Obstacles)
            {
                if (Overlaps(new NavObstacle(obstacle.GroundCenter, new Vector2(obstacle.Size.X, obstacle.Size.Z)), position, reachX, reachZ))
                {
                    return PlacementRejection.BlockedByObstacle;
                }
            }
        }

        GoodAmounts goods = view.SideOf(side)?.Goods ?? default;
        return goods.Covers(GoodAmounts.From(record.Cost))
            ? PlacementRejection.None
            : PlacementRejection.InsufficientResources;
    }

    private static int CountOwn(MatchView view, SideId side, DefinitionId definition)
    {
        int count = 0;
        foreach (BuildingView building in view.Buildings)
        {
            if (building.Side == side && building.Definition == definition)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>True when the view's Team fog shows the footprint's centre and four inset corners Visible (all of it without fog).</summary>
    private static bool IsFootprintVisible(MatchView view, MatchStartSettings settings, Vector3 center, float halfX, float halfZ)
    {
        if (view.Fog is not TeamFog fog)
        {
            return true;
        }

        (int width, int height, Vector2 origin) = FogOfWar.GridFor(settings.Map?.Size ?? settings.MapSize);
        float insetX = SimMath.Max(0.1f, halfX - 0.15f);
        float insetZ = SimMath.Max(0.1f, halfZ - 0.15f);
        return IsVisible(fog, width, height, origin, center)
            && IsVisible(fog, width, height, origin, center + new Vector3(insetX, 0f, insetZ))
            && IsVisible(fog, width, height, origin, center + new Vector3(-insetX, 0f, insetZ))
            && IsVisible(fog, width, height, origin, center + new Vector3(insetX, 0f, -insetZ))
            && IsVisible(fog, width, height, origin, center + new Vector3(-insetX, 0f, -insetZ));
    }

    private static bool IsVisible(TeamFog fog, int width, int height, Vector2 origin, Vector3 point)
    {
        int x = (int)SimMath.Floor((point.X - origin.X) / FogOfWar.CellSize);
        int z = (int)SimMath.Floor((point.Z - origin.Y) / FogOfWar.CellSize);
        return x >= 0 && x < width && z >= 0 && z < height && fog.Cells[(z * width) + x] == VisibilityState.Visible;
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
}
