using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.World;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>
/// Makes, redraws and frees building nodes from a <see cref="MatchView"/> by entity id, the same on
/// the Host, a LAN Guest and in a Replay: a node for each building the view shows in sight, none for
/// one its viewer never saw or only remembers (the minimap draws those from the view). A Side's
/// scene HQ draws its starting HQ: it hides while the view does not show it, so it can come back.
/// </summary>
internal sealed class BuildingViewSync
{
    /// <summary>How far from a Side's scene HQ an HQ may stand and still be drawn by it, while the scene HQ has no id yet.</summary>
    private const float SceneHqMatchDistance = 0.5f;

    private readonly MatchController _match;
    private readonly MatchViewNodes _nodes;
    private readonly Action<Building, BuildingView> _adopt;
    private readonly HashSet<EntityId> _shown = new();
    private readonly List<EntityId> _gone = new();

    /// <param name="match">The match the nodes draw.</param>
    /// <param name="nodes">The nodes this sync fills.</param>
    /// <param name="adopt">Ties a node just made for a building to where it runs: bound to the match on the Host, a remote view on a Guest.</param>
    public BuildingViewSync(MatchController match, MatchViewNodes nodes, Action<Building, BuildingView> adopt)
    {
        _match = match;
        _nodes = nodes;
        _adopt = adopt;
    }

    /// <summary>
    /// Draws the buildings of <paramref name="view"/>. A node the view no longer shows in sight dies
    /// when <paramref name="destroyed"/> holds it (the viewer saw it destroyed) and otherwise just goes.
    /// </summary>
    public void Show(MatchView view, IReadOnlySet<EntityId> destroyed)
    {
        _shown.Clear();
        foreach (BuildingView shown in view.Buildings)
        {
            if (shown.IsRemembered)
            {
                continue;
            }

            _shown.Add(shown.Id);
            Show(shown);
        }

        ShowRuleStates(view);
        _gone.Clear();
        foreach (EntityId id in _nodes.Entities.BuildingIds)
        {
            if (!_shown.Contains(id))
            {
                _gone.Add(id);
            }
        }

        foreach (EntityId id in _gone)
        {
            Hide(id, destroyed.Contains(id));
        }
    }

    /// <summary>Has each building in sight that a Side's Rule state is shown at show how far that state is.</summary>
    private void ShowRuleStates(MatchView view)
    {
        foreach (SideView side in view.Sides)
        {
            foreach (RuleStateView state in side.RuleStates)
            {
                if (_shown.Contains(state.ShownAt) && state.Measures.Count > 0 && _nodes.Entities.TryGetBuilding(state.ShownAt, out Building? building))
                {
                    building.ShowLevel(state.Measures[0].Amount);
                }
            }
        }
    }

    /// <summary>Draws building <paramref name="shown"/>, making its node the first time.</summary>
    public Building Show(BuildingView shown)
    {
        Building building = NodeFor(shown);
        building.ShowView(shown);
        return building;
    }

    /// <summary>
    /// Takes away the node of building <paramref name="id"/>: it dies when <paramref name="destroyed"/>
    /// (a scene HQ then stops being its Side's); otherwise a scene HQ only hides.
    /// </summary>
    public void Hide(EntityId id, bool destroyed)
    {
        if (!_nodes.Entities.RemoveBuilding(id, out Building? building) || !GodotObject.IsInstanceValid(building))
        {
            return;
        }

        _nodes.Unregister(building);
        bool sceneHq = building == _nodes.SceneHqs.GetValueOrDefault(building.Side);
        if (destroyed)
        {
            // A dying scene HQ is freed at the end of the frame: it can no longer draw its starting
            // HQ, so a restore in the same frame makes it a new node.
            if (sceneHq)
            {
                _nodes.SceneHqs.Remove(building.Side);
            }

            building.ShowDestroyed();
            return;
        }

        if (sceneHq)
        {
            HideSceneHq(building);
            return;
        }

        building.SyncGone(destroyed: false);
    }

    /// <summary>Hides a scene HQ the view does not show: it stays in the scene to draw its starting HQ again once seen.</summary>
    public static void HideSceneHq(Building hq)
    {
        hq.SetVisibleToPlayer(false);
        hq.Visible = false;
        SetHitBodyEnabled(hq, false);
    }

    private Building NodeFor(BuildingView shown)
    {
        EntityId id = shown.Id;
        DefinitionId type = shown.Definition;
        if (_nodes.Entities.TryGetBuilding(id, out Building? existing))
        {
            if (existing.Type == type && existing.Side == shown.Side)
            {
                return existing;
            }

            // A restored match handed the id to another building, or another Side has it now: its node is made anew in that Side's colour.
            Hide(id, destroyed: false);
        }

        if (_match.Config.Buildings.Find(type) is { IsHq: true }
            && _nodes.SceneHqs.GetValueOrDefault(shown.Side) is Building sceneHq && GodotObject.IsInstanceValid(sceneHq)
            && !sceneHq.IsQueuedForDeletion()
            && IsSceneHqOf(sceneHq, shown))
        {
            sceneHq.Visible = true;
            SetHitBodyEnabled(sceneHq, true);
            sceneHq.SetId(id);
            _nodes.Add(sceneHq);
            return sceneHq;
        }

        Building building = ArenaBuilder.CreateBuildingNode(
            $"{shown.Side}_{type}_{id.Value}",
            shown.Position.ToGodot(),
            shown.Side,
            type,
            _match.Config,
            _nodes.BuildingParent,
            startUnderConstruction: shown.IsUnderConstruction ?? true);
        // A quarter turn on the Build grid (ADR 0014) turns the node; its footprint geometry stays unturned in local space.
        building.Rotation = new Vector3(0f, shown.Yaw, 0f);
        building.SetId(id);
        _adopt(building, shown);
        _nodes.Add(building);
        return building;
    }

    /// <summary>
    /// Whether HQ <paramref name="shown"/> is the starting HQ <paramref name="sceneHq"/> draws: the
    /// one with its id, or before it has one, the one standing where the Map put it.
    /// </summary>
    private static bool IsSceneHqOf(Building sceneHq, BuildingView shown)
    {
        if (!sceneHq.Id.IsNone)
        {
            return sceneHq.Id == shown.Id;
        }

        Vector3 at = shown.Position.ToGodot();
        Vector3 scene = sceneHq.IsInsideTree() ? sceneHq.GlobalPosition : sceneHq.Position;
        return new Vector2(at.X - scene.X, at.Z - scene.Z).Length() <= SceneHqMatchDistance;
    }

    private static void SetHitBodyEnabled(Building building, bool enabled)
    {
        if (building.HitBody != null && GodotObject.IsInstanceValid(building.HitBody))
        {
            building.HitBody.CollisionLayer = enabled ? 1u : 0u;
            building.HitBody.CollisionMask = enabled ? 1u : 0u;
        }
    }
}
