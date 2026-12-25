using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Player;

/// <summary>
/// The local player's selection: a set of Unit ids (in the order they were picked) or one
/// building id, and the HUD's change event. The ids are the selection; an id may disappear from
/// the match at any time (destroyed, out of sight, rewound by a keyframe restore), and
/// <see cref="PruneMissing"/> drops those the latest <see cref="MatchView"/> no longer holds. Picking
/// maps a collider to its entity's id; the nodes picked are kept only to light their selection
/// ring and for callers that still order through nodes. A neutral Unit is only ever selected by itself, to look at:
/// it takes no Orders (<see cref="CanTakeOrders"/>).
/// </summary>
public sealed class SelectionManager
{
    private readonly List<EntityId> _unitIds = new();
    private readonly HashSet<EntityId> _unitIdSet = new();
    private readonly Dictionary<EntityId, Unit> _unitNodes = new();
    private readonly List<Unit> _resolvedUnits = new();
    private EntityId _buildingId = EntityId.None;
    private Building? _buildingNode;

    public event Action? SelectionChanged;

    /// <summary>The selected Units' ids, in the order they were picked.</summary>
    public IReadOnlyList<EntityId> SelectedUnitIds => _unitIds;

    /// <summary>The selected building's id; none when no building is selected.</summary>
    public EntityId SelectedBuildingId => _buildingId;

    /// <summary>The selected Units' nodes that still exist, in selection order.</summary>
    public IReadOnlyList<Unit> SelectedUnits
    {
        get
        {
            _resolvedUnits.Clear();
            foreach (EntityId id in _unitIds)
            {
                if (_unitNodes.TryGetValue(id, out Unit? unit) && GodotObject.IsInstanceValid(unit))
                {
                    _resolvedUnits.Add(unit);
                }
            }

            return _resolvedUnits;
        }
    }

    public Building? SelectedBuilding => _buildingNode != null && GodotObject.IsInstanceValid(_buildingNode) ? _buildingNode : null;
    public bool HasUnitSelection => _unitIds.Count > 0;

    /// <summary>True when Units are selected that somebody gives Orders to, so not a neutral one.</summary>
    public bool CanTakeOrders => HasUnitSelection && !IsNeutralSelected;

    private bool IsNeutralSelected => _unitIds.Count == 1 && _unitNodes.TryGetValue(_unitIds[0], out Unit? unit) && IsNeutral(unit);

    public bool HasBuildingSelection => !_buildingId.IsNone;

    /// <summary>True when Unit or building <paramref name="id"/> is selected.</summary>
    public bool Contains(EntityId id) => !id.IsNone && (_unitIdSet.Contains(id) || _buildingId == id);

    /// <summary>The id a picked entity node stands for in the match and its views.</summary>
    public static EntityId IdOf(SideEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        return entity.Id;
    }

    /// <summary>
    /// Drops Units and buildings whose nodes were freed or died (a LAN Guest has no view to prune by). A Unit
    /// that <paramref name="match"/> now shows with another node, such as a Hero that left its body, stays selected.
    /// </summary>
    public void PruneDeadEntities(MatchController? match)
    {
        bool changed = false;
        for (int i = _unitIds.Count - 1; i >= 0; i--)
        {
            EntityId id = _unitIds[i];
            _unitNodes.TryGetValue(id, out Unit? unit);
            if (match != null && match.TryGetUnit(id, out Unit? shown) && shown != unit && shown.IsAlive)
            {
                _unitNodes[id] = shown;
                shown.SetSelected(true);
                changed = true;
            }
            else if (!GodotObject.IsInstanceValid(unit) || !unit.IsAlive)
            {
                RemoveUnitAt(i);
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
    /// Drops the ids <paramref name="view"/> no longer holds: dead Units and buildings, and enemies
    /// that left sight (a remembered building stays). Run on every new view, a keyframe restore's too.
    /// </summary>
    public void PruneMissing(MatchView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        bool changed = false;
        for (int i = _unitIds.Count - 1; i >= 0; i--)
        {
            if (!view.TryGetUnit(_unitIds[i], out _))
            {
                RemoveUnitAt(i);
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
        bool changed = _unitIds.Count > 0 || !_buildingId.IsNone;
        ClearWithoutNotify();
        if (changed)
        {
            SelectionChanged?.Invoke();
        }
    }

    public void SelectSingleUnit(Unit unit)
    {
        if (unit == null)
        {
            Clear();
            return;
        }

        ClearWithoutNotify();
        AddUnit(unit);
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

    public void ToggleUnit(Unit unit)
    {
        if (unit == null)
        {
            return;
        }

        if (IsNeutral(unit))
        {
            return;
        }

        ClearBuilding();
        ClearNeutral();
        int index = _unitIds.IndexOf(IdOf(unit));
        if (index >= 0)
        {
            RemoveUnitAt(index);
        }
        else
        {
            AddUnit(unit);
        }

        SelectionChanged?.Invoke();
    }

    public void ReplaceWithUnits(IReadOnlyList<Unit> units)
    {
        ClearWithoutNotify();
        if (units != null)
        {
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] != null)
                {
                    AddUnit(units[i]);
                }
            }
        }

        SelectionChanged?.Invoke();
    }

    public void AddUnits(IReadOnlyList<Unit> units)
    {
        if (units == null || units.Count == 0)
        {
            return;
        }

        bool changed = !_buildingId.IsNone;
        ClearBuilding();
        changed |= ClearNeutral();
        for (int i = 0; i < units.Count; i++)
        {
            if (units[i] != null)
            {
                changed |= AddUnit(units[i]);
            }
        }

        if (changed)
        {
            SelectionChanged?.Invoke();
        }
    }

    /// <summary>Keeps only the selected Units among <paramref name="ids"/>.</summary>
    public void KeepOnly(IReadOnlyCollection<EntityId> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        HashSet<EntityId> keep = new(ids);
        bool changed = false;
        for (int i = _unitIds.Count - 1; i >= 0; i--)
        {
            if (!keep.Contains(_unitIds[i]))
            {
                RemoveUnitAt(i);
                changed = true;
            }
        }

        if (changed)
        {
            SelectionChanged?.Invoke();
        }
    }

    /// <summary>Removes Unit <paramref name="id"/> from the selection.</summary>
    public void RemoveUnit(EntityId id)
    {
        int index = _unitIds.IndexOf(id);
        if (index >= 0)
        {
            RemoveUnitAt(index);
            SelectionChanged?.Invoke();
        }
    }

    private bool AddUnit(Unit unit)
    {
        EntityId id = IdOf(unit);
        if (!_unitIdSet.Add(id))
        {
            return false;
        }

        _unitIds.Add(id);
        _unitNodes[id] = unit;
        unit.SetSelected(true);
        return true;
    }

    private void RemoveUnitAt(int index)
    {
        EntityId id = _unitIds[index];
        _unitIds.RemoveAt(index);
        _unitIdSet.Remove(id);
        if (_unitNodes.Remove(id, out Unit? unit) && GodotObject.IsInstanceValid(unit))
        {
            unit.SetSelected(false);
        }
    }

    private static bool IsNeutral(Unit unit) => GodotObject.IsInstanceValid(unit) && unit.Side == SideId.Neutral;

    /// <summary>Drops a selected neutral Unit, which shares its selection with nobody; true when there was one.</summary>
    private bool ClearNeutral()
    {
        if (!IsNeutralSelected)
        {
            return false;
        }

        RemoveUnitAt(0);
        return true;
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
        for (int i = _unitIds.Count - 1; i >= 0; i--)
        {
            RemoveUnitAt(i);
        }

        ClearBuilding();
    }
}
