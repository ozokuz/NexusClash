using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Player;

/// <summary>
/// The local player's selection: a set of Robot ids (in the order they were picked) or one
/// building id, and the HUD's change event. The ids are the selection; an id may disappear from
/// the match at any time (destroyed, out of sight, rewound by a keyframe restore), and
/// <see cref="PruneMissing"/> drops those the latest <see cref="MatchView"/> no longer holds. Picking
/// maps a collider to its entity's id; the nodes picked are kept only to light their selection
/// ring and for callers that still order through nodes.
/// </summary>
public sealed class SelectionManager
{
    private readonly List<EntityId> _robotIds = new();
    private readonly HashSet<EntityId> _robotIdSet = new();
    private readonly Dictionary<EntityId, Robot> _robotNodes = new();
    private readonly List<Robot> _resolvedRobots = new();
    private EntityId _buildingId = EntityId.None;
    private Building? _buildingNode;

    public event Action? SelectionChanged;

    /// <summary>The selected Robots' ids, in the order they were picked.</summary>
    public IReadOnlyList<EntityId> SelectedRobotIds => _robotIds;

    /// <summary>The selected building's id; none when no building is selected.</summary>
    public EntityId SelectedBuildingId => _buildingId;

    /// <summary>The selected Robots' nodes that still exist, in selection order.</summary>
    public IReadOnlyList<Robot> SelectedRobots
    {
        get
        {
            _resolvedRobots.Clear();
            foreach (EntityId id in _robotIds)
            {
                if (_robotNodes.TryGetValue(id, out Robot? robot) && GodotObject.IsInstanceValid(robot))
                {
                    _resolvedRobots.Add(robot);
                }
            }

            return _resolvedRobots;
        }
    }

    public Building? SelectedBuilding => _buildingNode != null && GodotObject.IsInstanceValid(_buildingNode) ? _buildingNode : null;
    public bool HasRobotSelection => _robotIds.Count > 0;
    public bool HasBuildingSelection => !_buildingId.IsNone;

    /// <summary>True when Robot or building <paramref name="id"/> is selected.</summary>
    public bool Contains(EntityId id) => !id.IsNone && (_robotIdSet.Contains(id) || _buildingId == id);

    /// <summary>The id a picked entity node stands for in the match and its views.</summary>
    public static EntityId IdOf(SideEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        return new EntityId(entity.NetId);
    }

    /// <summary>Drops Robots and buildings whose nodes were freed or died (a LAN Guest has no view to prune by).</summary>
    public void PruneDeadEntities()
    {
        bool changed = false;
        for (int i = _robotIds.Count - 1; i >= 0; i--)
        {
            EntityId id = _robotIds[i];
            if (!_robotNodes.TryGetValue(id, out Robot? robot) || !GodotObject.IsInstanceValid(robot) || !robot.IsAlive)
            {
                RemoveRobotAt(i);
                changed = true;
            }
        }

        if (!_buildingId.IsNone && (_buildingNode == null || !GodotObject.IsInstanceValid(_buildingNode) || !_buildingNode.IsAlive))
        {
            ClearBuilding();
            changed = true;
        }

        if (changed)
        {
            SelectionChanged?.Invoke();
        }
    }

    /// <summary>
    /// Drops the ids <paramref name="view"/> no longer holds: dead Robots and buildings, and enemies
    /// that left sight (a remembered building stays). Run on every new view, a keyframe restore's too.
    /// </summary>
    public void PruneMissing(MatchView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        bool changed = false;
        for (int i = _robotIds.Count - 1; i >= 0; i--)
        {
            if (!view.TryGetRobot(_robotIds[i], out _))
            {
                RemoveRobotAt(i);
                changed = true;
            }
        }

        if (!_buildingId.IsNone && !view.TryGetBuilding(_buildingId, out _))
        {
            ClearBuilding();
            changed = true;
        }

        if (changed)
        {
            SelectionChanged?.Invoke();
        }
    }

    public void Clear()
    {
        bool changed = _robotIds.Count > 0 || !_buildingId.IsNone;
        ClearWithoutNotify();
        if (changed)
        {
            SelectionChanged?.Invoke();
        }
    }

    public void SelectSingleRobot(Robot robot)
    {
        if (robot == null)
        {
            Clear();
            return;
        }

        ClearWithoutNotify();
        AddRobot(robot);
        SelectionChanged?.Invoke();
    }

    public void SelectSingleBuilding(Building? building)
    {
        if (building == null)
        {
            Clear();
            return;
        }

        ClearWithoutNotify();
        _buildingId = IdOf(building);
        _buildingNode = building;
        building.SetSelected(true);
        SelectionChanged?.Invoke();
    }

    public void ToggleRobot(Robot robot)
    {
        if (robot == null)
        {
            return;
        }

        ClearBuilding();
        int index = _robotIds.IndexOf(IdOf(robot));
        if (index >= 0)
        {
            RemoveRobotAt(index);
        }
        else
        {
            AddRobot(robot);
        }

        SelectionChanged?.Invoke();
    }

    public void ReplaceWithRobots(IReadOnlyList<Robot> robots)
    {
        ClearWithoutNotify();
        if (robots != null)
        {
            for (int i = 0; i < robots.Count; i++)
            {
                if (robots[i] != null)
                {
                    AddRobot(robots[i]);
                }
            }
        }

        SelectionChanged?.Invoke();
    }

    public void AddRobots(IReadOnlyList<Robot> robots)
    {
        if (robots == null || robots.Count == 0)
        {
            return;
        }

        bool changed = !_buildingId.IsNone;
        ClearBuilding();
        for (int i = 0; i < robots.Count; i++)
        {
            if (robots[i] != null)
            {
                changed |= AddRobot(robots[i]);
            }
        }

        if (changed)
        {
            SelectionChanged?.Invoke();
        }
    }

    /// <summary>Keeps only the selected Robots among <paramref name="ids"/>.</summary>
    public void KeepOnly(IReadOnlyCollection<EntityId> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        HashSet<EntityId> keep = new(ids);
        bool changed = false;
        for (int i = _robotIds.Count - 1; i >= 0; i--)
        {
            if (!keep.Contains(_robotIds[i]))
            {
                RemoveRobotAt(i);
                changed = true;
            }
        }

        if (changed)
        {
            SelectionChanged?.Invoke();
        }
    }

    /// <summary>Removes Robot <paramref name="id"/> from the selection.</summary>
    public void RemoveRobot(EntityId id)
    {
        int index = _robotIds.IndexOf(id);
        if (index >= 0)
        {
            RemoveRobotAt(index);
            SelectionChanged?.Invoke();
        }
    }

    private bool AddRobot(Robot robot)
    {
        EntityId id = IdOf(robot);
        if (!_robotIdSet.Add(id))
        {
            return false;
        }

        _robotIds.Add(id);
        _robotNodes[id] = robot;
        robot.SetSelected(true);
        return true;
    }

    private void RemoveRobotAt(int index)
    {
        EntityId id = _robotIds[index];
        _robotIds.RemoveAt(index);
        _robotIdSet.Remove(id);
        if (_robotNodes.Remove(id, out Robot? robot) && GodotObject.IsInstanceValid(robot))
        {
            robot.SetSelected(false);
        }
    }

    private void ClearBuilding()
    {
        if (_buildingNode != null && GodotObject.IsInstanceValid(_buildingNode))
        {
            _buildingNode.SetSelected(false);
        }

        _buildingNode = null;
        _buildingId = EntityId.None;
    }

    private void ClearWithoutNotify()
    {
        for (int i = _robotIds.Count - 1; i >= 0; i--)
        {
            RemoveRobotAt(i);
        }

        ClearBuilding();
    }
}
