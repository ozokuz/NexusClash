using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World;

namespace NexusClash.Player;

/// <summary>Camera raycasting, ground-plane intersection, click/box selection, and combat robot selection helpers.</summary>
internal static class PlayerWorldPicking
{
    /// <summary>
    /// Selects the Robot or building under <paramref name="screenPos"/> if it belongs to
    /// <paramref name="selectableSide"/>; with no Side (a Spectator), any Robot or building in view.
    /// </summary>
    public static void PerformClickSelection(
        Camera3D? mainCamera,
        SideId? selectableSide,
        SelectionManager selection,
        Vector2 screenPos,
        bool shiftHeld)
    {
        if (mainCamera == null)
        {
            return;
        }

        if (TryRaycastWorld(mainCamera, screenPos, out Node? hitNode, out _) && hitNode != null)
        {
            Robot? hitRobot = FindAncestor<Robot>(hitNode);
            if (hitRobot != null && hitRobot.IsAlive && IsSelectable(hitRobot, selectableSide))
            {
                if (shiftHeld)
                {
                    selection.ToggleRobot(hitRobot);
                }
                else
                {
                    selection.SelectSingleRobot(hitRobot);
                }
                return;
            }

            Building? hitBuilding = FindAncestor<Building>(hitNode);
            if (hitBuilding != null && hitBuilding.IsAlive && IsSelectable(hitBuilding, selectableSide))
            {
                if (!shiftHeld)
                {
                    selection.SelectSingleBuilding(hitBuilding);
                }
                return;
            }
        }

        if (!shiftHeld)
        {
            selection.Clear();
        }
    }

    /// <summary>
    /// Selects the Robots of <paramref name="selectableSide"/> inside the dragged box; with no Side
    /// (a Spectator), the Robots in view of whichever Sides are inside it.
    /// </summary>
    public static void PerformBoxSelection(
        Camera3D? mainCamera,
        MatchController? activeMatch,
        SideId? selectableSide,
        SelectionManager selection,
        List<Robot> boxCandidates,
        Vector2 startScreenPos,
        Vector2 endScreenPos,
        bool shiftHeld)
    {
        if (mainCamera == null)
        {
            return;
        }

        Rect2 selectionRect = BuildScreenRect(startScreenPos, endScreenPos);
        boxCandidates.Clear();

        IReadOnlyList<SideId> sides = activeMatch == null ? System.Array.Empty<SideId>()
            : selectableSide is SideId own ? new[] { own }
            : activeMatch.SideIds;
        foreach (SideId side in sides)
        {
            IReadOnlyList<Robot> sideRobots = activeMatch!.GetRobots(side);
            for (int i = 0; i < sideRobots.Count; i++)
            {
                Robot robot = sideRobots[i];
                if (robot == null || !GodotObject.IsInstanceValid(robot) || !robot.IsAlive || !IsSelectable(robot, selectableSide))
                {
                    continue;
                }

                Vector3 worldCenter = (robot.IsInsideTree() ? robot.GlobalPosition : robot.Position) + Vector3.Up * 0.6f;
                if (mainCamera.IsPositionBehind(worldCenter))
                {
                    continue;
                }

                Vector2 projected = mainCamera.UnprojectPosition(worldCenter);
                if (selectionRect.HasPoint(projected))
                {
                    boxCandidates.Add(robot);
                }
            }
        }

        if (shiftHeld)
        {
            selection.AddRobots(boxCandidates);
        }
        else
        {
            selection.ReplaceWithRobots(boxCandidates);
        }
    }

    public static bool SelectAllCombatRobots(
        MatchController match,
        SideId localSide,
        SelectionManager selection,
        List<Robot> combatRobotBuffer,
        bool addToSelection)
    {
        combatRobotBuffer.Clear();
        IReadOnlyList<Robot> robots = match.GetRobots(localSide);
        for (int i = 0; i < robots.Count; i++)
        {
            Robot robot = robots[i];
            if (robot != null && GodotObject.IsInstanceValid(robot) && robot.IsAlive && robot.Type == RobotType.CombatRobot)
            {
                combatRobotBuffer.Add(robot);
            }
        }

        if (combatRobotBuffer.Count == 0)
        {
            return false;
        }

        if (addToSelection)
        {
            selection.AddRobots(combatRobotBuffer);
        }
        else
        {
            selection.ReplaceWithRobots(combatRobotBuffer);
        }

        return true;
    }

    /// <summary>A Robot or building of one's own Side, or for a Spectator any one shown in the current fog view.</summary>
    private static bool IsSelectable(SideEntity entity, SideId? selectableSide) =>
        selectableSide is SideId side ? entity.Side == side : entity.IsVisibleToPlayer;

    public static bool TryRaycastWorld(Camera3D? mainCamera, Vector2 screenPos, out Node? hitNode, out Vector3 hitPoint)
    {
        hitNode = null;
        hitPoint = Vector3.Zero;

        if (mainCamera == null || !mainCamera.IsInsideTree())
        {
            return false;
        }

        PhysicsDirectSpaceState3D? spaceState = mainCamera.GetWorld3D()?.DirectSpaceState;
        if (spaceState == null)
        {
            return false;
        }

        Vector3 from = mainCamera.ProjectRayOrigin(screenPos);
        Vector3 to = from + mainCamera.ProjectRayNormal(screenPos) * 500f;
        var query = PhysicsRayQueryParameters3D.Create(from, to);
        Godot.Collections.Dictionary hit = spaceState.IntersectRay(query);
        if (hit.Count == 0)
        {
            return false;
        }

        hitPoint = (Vector3)hit["position"];
        hitNode = hit["collider"].AsGodotObject() as Node;
        return hitNode != null;
    }

    /// <summary>
    /// Where the camera ray through <paramref name="screenPos"/> meets the ground: the Map's
    /// stepped ground and Ramps when <paramref name="terrain"/> is given, else the y = 0 plane.
    /// </summary>
    public static bool TryIntersectGround(Camera3D? mainCamera, Vector2 screenPos, MapTerrain? terrain, out Vector3 groundPoint)
    {
        groundPoint = Vector3.Zero;
        if (mainCamera == null)
        {
            return false;
        }

        Vector3 origin = mainCamera.ProjectRayOrigin(screenPos);
        Vector3 dir = mainCamera.ProjectRayNormal(screenPos);
        if (terrain != null)
        {
            bool hitGround = terrain.TryIntersectRay(origin.ToNumerics(), dir.ToNumerics(), out System.Numerics.Vector3 terrainPoint);
            groundPoint = terrainPoint.ToGodot();
            return hitGround;
        }

        Plane groundPlane = new(Vector3.Up, 0f);
        Vector3? hit = groundPlane.IntersectsRay(origin, dir);
        if (!hit.HasValue)
        {
            return false;
        }

        groundPoint = hit.Value;
        return true;
    }

    public static Rect2 BuildScreenRect(Vector2 a, Vector2 b)
    {
        Vector2 min = new(Mathf.Min(a.X, b.X), Mathf.Min(a.Y, b.Y));
        Vector2 max = new(Mathf.Max(a.X, b.X), Mathf.Max(a.Y, b.Y));
        return new Rect2(min, max - min);
    }

    public static T? FindAncestor<T>(Node? node) where T : Node
    {
        Node? current = node;
        while (current != null)
        {
            if (current is T match)
            {
                return match;
            }

            current = current.GetParent();
        }
        return null;
    }
}
