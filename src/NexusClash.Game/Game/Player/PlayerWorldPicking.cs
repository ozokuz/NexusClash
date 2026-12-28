using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Godot;
using NexusClash.Cards.Props;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Piles;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World;
using NexusClash.World.Carts;
using NexusClash.World.Links;
using NexusClash.World.Stakes;
using NexusClash.World.Wounded;

namespace NexusClash.Player;

/// <summary>Camera raycasting, ground-plane intersection, click/box selection, and combat unit selection helpers.</summary>
internal static class PlayerWorldPicking
{
    /// <summary>How far a click reaches, in metres.</summary>
    private const float Reach = 500f;

    /// <summary>
    /// Selects the Unit or building under <paramref name="screenPos"/> if it belongs to
    /// <paramref name="selectableSide"/> or is neutral and in view; with no Side (a Spectator), any Unit or building in view.
    /// </summary>
    public static void PerformClickSelection(
        Camera3D? mainCamera,
        SideId? selectableSide,
        SelectionManager selection,
        Vector2 screenPos,
        bool addHeld)
    {
        if (mainCamera == null)
        {
            return;
        }

        // Nobody selects a Deposit, so one never hides what stands behind it.
        if (TryRaycastWorld(mainCamera, screenPos, out Node? hitNode, out _, passesDeposits: true) && hitNode != null)
        {
            Unit? hitUnit = FindAncestor<Unit>(hitNode);
            if (hitUnit != null && hitUnit.IsAlive && IsSelectable(hitUnit, selectableSide))
            {
                if (addHeld)
                {
                    selection.ToggleUnit(hitUnit);
                }
                else
                {
                    selection.SelectSingleUnit(hitUnit);
                }
                return;
            }

            Building? hitBuilding = FindAncestor<Building>(hitNode);
            if (hitBuilding != null && hitBuilding.IsAlive && IsSelectable(hitBuilding, selectableSide))
            {
                if (!addHeld)
                {
                    selection.SelectSingleBuilding(hitBuilding);
                }
                return;
            }
        }

        if (!addHeld)
        {
            selection.Clear();
        }
    }

    /// <summary>
    /// Selects the Units of <paramref name="selectableSide"/> inside the dragged box; with no Side
    /// (a Spectator), the Units in view of whichever Sides are inside it.
    /// </summary>
    public static void PerformBoxSelection(
        Camera3D? mainCamera,
        MatchController? activeMatch,
        SideId? selectableSide,
        SelectionManager selection,
        List<Unit> boxCandidates,
        Vector2 startScreenPos,
        Vector2 endScreenPos,
        bool addHeld)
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
            IReadOnlyList<Unit> sideUnits = activeMatch!.GetUnits(side);
            for (int i = 0; i < sideUnits.Count; i++)
            {
                Unit unit = sideUnits[i];
                if (unit == null || !GodotObject.IsInstanceValid(unit) || !unit.IsAlive || !IsSelectable(unit, selectableSide))
                {
                    continue;
                }

                Vector3 worldCenter = (unit.IsInsideTree() ? unit.GlobalPosition : unit.Position) + Vector3.Up * 0.6f;
                if (mainCamera.IsPositionBehind(worldCenter))
                {
                    continue;
                }

                Vector2 projected = mainCamera.UnprojectPosition(worldCenter);
                if (selectionRect.HasPoint(projected))
                {
                    boxCandidates.Add(unit);
                }
            }
        }

        if (addHeld)
        {
            selection.AddUnits(boxCandidates);
        }
        else
        {
            selection.ReplaceWithUnits(boxCandidates);
        }
    }

    /// <summary>Selects the Combat units, with those that only help the others, without the Hero, which has its own key.</summary>
    public static bool SelectAllCombatUnits(
        MatchController match,
        SideId localSide,
        SelectionManager selection,
        List<Unit> combatUnitBuffer,
        bool addToSelection)
    {
        combatUnitBuffer.Clear();
        IReadOnlyList<Unit> units = match.GetUnits(localSide);
        for (int i = 0; i < units.Count; i++)
        {
            Unit unit = units[i];
            if (unit != null && GodotObject.IsInstanceValid(unit) && unit.IsAlive && unit.IsCombatUnit)
            {
                combatUnitBuffer.Add(unit);
            }
        }

        if (combatUnitBuffer.Count == 0)
        {
            return false;
        }

        if (addToSelection)
        {
            selection.AddUnits(combatUnitBuffer);
        }
        else
        {
            selection.ReplaceWithUnits(combatUnitBuffer);
        }

        return true;
    }

    /// <summary>A Unit or building of one's own Side, a neutral one in view, or for a Spectator any one shown in the current fog view.</summary>
    private static bool IsSelectable(SideEntity entity, SideId? selectableSide) =>
        selectableSide is SideId side && entity.Side != SideId.Neutral ? entity.Side == side : entity.IsVisibleToPlayer;

    /// <summary>What is under <paramref name="screenPos"/>, and where, for those who don't ask which Deposit it is: one is hit as the node that draws them all.</summary>
    /// <param name="passesDeposits">True to look through Deposits at what stands behind them.</param>
    public static bool TryRaycastWorld(Camera3D? mainCamera, Vector2 screenPos, [NotNullWhen(true)] out Node? hitNode, out Vector3 hitPoint, bool passesDeposits = false) =>
        TryRaycastWorld(mainCamera, screenPos, out hitNode, out _, out hitPoint, passesDeposits);

    /// <summary>
    /// What is under <paramref name="screenPos"/>, and where. A Unit, a building or anything else that takes a click of its own wins over a Deposit in front of it, as a wood would hide it from every
    /// Order. What the player can't see is passed, or the click would give it away. Of a Deposit it gives the place at its foot, as the crown of a tree hangs far above ground that anybody could go to.
    /// </summary>
    /// <param name="passesDeposits">True to look through Deposits at what stands behind them.</param>
    public static bool TryRaycastWorld(
        Camera3D? mainCamera, Vector2 screenPos, [NotNullWhen(true)] out Node? hitNode, out Deposit? deposit, out Vector3 hitPoint, bool passesDeposits = false)
    {
        hitNode = null;
        deposit = null;
        hitPoint = Vector3.Zero;
        if (mainCamera == null || !mainCamera.IsInsideTree())
        {
            return false;
        }

        Vector3 from = mainCamera.ProjectRayOrigin(screenPos);
        Vector3 direction = mainCamera.ProjectRayNormal(screenPos);
        (hitNode, hitPoint) = FirstBodyInSight(mainCamera, from, from + (direction * Reach));
        if (passesDeposits || (hitNode != null && WinsOverDeposits(hitNode)) || DepositBatches.FindFor(mainCamera) is not DepositBatches batches)
        {
            return hitNode != null;
        }

        if (batches.FirstOn(from, direction, hitNode != null ? from.DistanceTo(hitPoint) : Reach) is var (found, distance))
        {
            hitNode = batches;
            deposit = found;
            hitPoint = found.GetClosestEdgePoint(from + (direction * distance));
        }

        return hitNode != null;
    }

    /// <summary>The first body between two points, without those of Units and buildings that the player doesn't see.</summary>
    private static (Node? Node, Vector3 Point) FirstBodyInSight(Camera3D camera, Vector3 from, Vector3 to)
    {
        if (camera.GetWorld3D()?.DirectSpaceState is not PhysicsDirectSpaceState3D space)
        {
            return default;
        }

        // All are freed here: a pick on every mouse move would leave thousands to .NET's finalizer, which may still run while Godot quits.
        using var query = PhysicsRayQueryParameters3D.Create(from, to);
        Godot.Collections.Array<Rid> hidden = [];
        while (true)
        {
            using Godot.Collections.Dictionary hit = space.IntersectRay(query);
            if (hit.Count == 0)
            {
                return default;
            }

            var node = hit["collider"].AsGodotObject() as Node;
            if (FindAncestor<SideEntity>(node) is not { IsVisibleToPlayer: false })
            {
                return (node, (Vector3)hit["position"]);
            }

            hidden.Add((Rid)hit["rid"]);
            query.Exclude = hidden;
        }
    }

    /// <summary>True for what is small or matters more than a Deposit in front of it: all but the ground, rocks, and what is laid out on it.</summary>
    private static bool WinsOverDeposits(Node hit)
    {
        for (Node? node = hit; node != null; node = node.GetParent())
        {
            if (node is SideEntity or CartVisual or BalloonVisual or WoundedVisual or Pile or ClaimStake or CardProp)
            {
                return true;
            }
        }

        return false;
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
