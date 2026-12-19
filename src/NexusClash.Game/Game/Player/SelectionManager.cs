using System.Collections.Generic;
using System;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Player;

/// <summary>Tracks the local player's currently selected Robots or single building and notifies the HUD on changes.</summary>
public sealed class SelectionManager
{
    private readonly List<Robot> _selectedRobots = new();
    private Building? _selectedBuilding;

    public event Action? SelectionChanged;

    public IReadOnlyList<Robot> SelectedRobots => _selectedRobots;
    public Building? SelectedBuilding => _selectedBuilding;
    public bool HasRobotSelection => _selectedRobots.Count > 0;
    public bool HasBuildingSelection => _selectedBuilding != null && GodotObject.IsInstanceValid(_selectedBuilding);

    public void PruneDeadEntities()
    {
        bool changed = false;

        for (int i = _selectedRobots.Count - 1; i >= 0; i--)
        {
            Robot r = _selectedRobots[i];
            if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive)
            {
                _selectedRobots.RemoveAt(i);
                changed = true;
            }
        }

        if (_selectedBuilding != null && (!GodotObject.IsInstanceValid(_selectedBuilding) || !_selectedBuilding.IsAlive))
        {
            _selectedBuilding = null;
            changed = true;
        }

        if (changed)
        {
            SelectionChanged?.Invoke();
        }
    }

    /// <summary>
    /// Drops what <paramref name="view"/> no longer holds: dead Robots and buildings, and enemies that
    /// left sight (a remembered building stays). Run on every new view, a keyframe restore's too.
    /// </summary>
    public void PruneMissing(MatchView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        bool changed = false;
        for (int i = _selectedRobots.Count - 1; i >= 0; i--)
        {
            Robot robot = _selectedRobots[i];
            if (!GodotObject.IsInstanceValid(robot) || !view.TryGetRobot(new EntityId(robot.NetId), out _))
            {
                if (GodotObject.IsInstanceValid(robot))
                {
                    robot.SetSelected(false);
                }

                _selectedRobots.RemoveAt(i);
                changed = true;
            }
        }

        if (_selectedBuilding != null
            && (!GodotObject.IsInstanceValid(_selectedBuilding) || !view.TryGetBuilding(new EntityId(_selectedBuilding.NetId), out _)))
        {
            if (GodotObject.IsInstanceValid(_selectedBuilding))
            {
                _selectedBuilding.SetSelected(false);
            }

            _selectedBuilding = null;
            changed = true;
        }

        if (changed)
        {
            SelectionChanged?.Invoke();
        }
    }

    public void Clear()
    {
        bool changed = _selectedRobots.Count > 0 || _selectedBuilding != null;

        for (int i = 0; i < _selectedRobots.Count; i++)
        {
            if (_selectedRobots[i] != null && GodotObject.IsInstanceValid(_selectedRobots[i]))
            {
                _selectedRobots[i].SetSelected(false);
            }
        }
        _selectedRobots.Clear();

        if (_selectedBuilding != null && GodotObject.IsInstanceValid(_selectedBuilding))
        {
            _selectedBuilding.SetSelected(false);
        }
        _selectedBuilding = null;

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
        _selectedRobots.Add(robot);
        robot.SetSelected(true);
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
        _selectedBuilding = building;
        _selectedBuilding.SetSelected(true);
        SelectionChanged?.Invoke();
    }

    public void ToggleRobot(Robot robot)
    {
        if (robot == null)
        {
            return;
        }

        if (_selectedBuilding != null)
        {
            if (GodotObject.IsInstanceValid(_selectedBuilding))
            {
                _selectedBuilding.SetSelected(false);
            }
            _selectedBuilding = null;
        }

        if (_selectedRobots.Contains(robot))
        {
            _selectedRobots.Remove(robot);
            robot.SetSelected(false);
        }
        else
        {
            _selectedRobots.Add(robot);
            robot.SetSelected(true);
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
                Robot r = robots[i];
                if (r != null && !_selectedRobots.Contains(r))
                {
                    _selectedRobots.Add(r);
                    r.SetSelected(true);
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

        bool changed = false;

        if (_selectedBuilding != null)
        {
            if (GodotObject.IsInstanceValid(_selectedBuilding))
            {
                _selectedBuilding.SetSelected(false);
            }
            _selectedBuilding = null;
            changed = true;
        }

        for (int i = 0; i < robots.Count; i++)
        {
            Robot r = robots[i];
            if (r != null && !_selectedRobots.Contains(r))
            {
                _selectedRobots.Add(r);
                r.SetSelected(true);
                changed = true;
            }
        }

        if (changed)
        {
            SelectionChanged?.Invoke();
        }
    }

    private void ClearWithoutNotify()
    {
        for (int i = 0; i < _selectedRobots.Count; i++)
        {
            if (_selectedRobots[i] != null && GodotObject.IsInstanceValid(_selectedRobots[i]))
            {
                _selectedRobots[i].SetSelected(false);
            }
        }
        _selectedRobots.Clear();

        if (_selectedBuilding != null && GodotObject.IsInstanceValid(_selectedBuilding))
        {
            _selectedBuilding.SetSelected(false);
        }
        _selectedBuilding = null;
    }
}
