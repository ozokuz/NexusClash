using System.Collections.Generic;
using System;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;

namespace NexusClash.Player;

/// <summary>Tracks the local player's currently selected Robots or single building and notifies the HUD on changes.</summary>
public sealed class SelectionManager
{
    private readonly List<Robot> selectedRobots = new();
    private Building? selectedBuilding;

    public event Action? SelectionChanged;

    public IReadOnlyList<Robot> SelectedRobots => selectedRobots;
    public Building? SelectedBuilding => selectedBuilding;
    public bool HasRobotSelection => selectedRobots.Count > 0;
    public bool HasBuildingSelection => selectedBuilding != null && GodotObject.IsInstanceValid(selectedBuilding);

    public void PruneDeadEntities()
    {
        bool changed = false;

        for (int i = selectedRobots.Count - 1; i >= 0; i--)
        {
            Robot r = selectedRobots[i];
            if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive)
            {
                selectedRobots.RemoveAt(i);
                changed = true;
            }
        }

        if (selectedBuilding != null && (!GodotObject.IsInstanceValid(selectedBuilding) || !selectedBuilding.IsAlive))
        {
            selectedBuilding = null;
            changed = true;
        }

        if (changed)
        {
            SelectionChanged?.Invoke();
        }
    }

    public void Clear()
    {
        bool changed = selectedRobots.Count > 0 || selectedBuilding != null;

        for (int i = 0; i < selectedRobots.Count; i++)
        {
            if (selectedRobots[i] != null && GodotObject.IsInstanceValid(selectedRobots[i]))
            {
                selectedRobots[i].SetSelected(false);
            }
        }
        selectedRobots.Clear();

        if (selectedBuilding != null && GodotObject.IsInstanceValid(selectedBuilding))
        {
            selectedBuilding.SetSelected(false);
        }
        selectedBuilding = null;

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
        selectedRobots.Add(robot);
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
        selectedBuilding = building;
        selectedBuilding.SetSelected(true);
        SelectionChanged?.Invoke();
    }

    public void ToggleRobot(Robot robot)
    {
        if (robot == null)
        {
            return;
        }

        if (selectedBuilding != null)
        {
            if (GodotObject.IsInstanceValid(selectedBuilding))
            {
                selectedBuilding.SetSelected(false);
            }
            selectedBuilding = null;
        }

        if (selectedRobots.Contains(robot))
        {
            selectedRobots.Remove(robot);
            robot.SetSelected(false);
        }
        else
        {
            selectedRobots.Add(robot);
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
                if (r != null && !selectedRobots.Contains(r))
                {
                    selectedRobots.Add(r);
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

        if (selectedBuilding != null)
        {
            if (GodotObject.IsInstanceValid(selectedBuilding))
            {
                selectedBuilding.SetSelected(false);
            }
            selectedBuilding = null;
            changed = true;
        }

        for (int i = 0; i < robots.Count; i++)
        {
            Robot r = robots[i];
            if (r != null && !selectedRobots.Contains(r))
            {
                selectedRobots.Add(r);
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
        for (int i = 0; i < selectedRobots.Count; i++)
        {
            if (selectedRobots[i] != null && GodotObject.IsInstanceValid(selectedRobots[i]))
            {
                selectedRobots[i].SetSelected(false);
            }
        }
        selectedRobots.Clear();

        if (selectedBuilding != null && GodotObject.IsInstanceValid(selectedBuilding))
        {
            selectedBuilding.SetSelected(false);
        }
        selectedBuilding = null;
    }
}
