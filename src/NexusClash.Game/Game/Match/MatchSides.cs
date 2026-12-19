using System.Collections.Generic;
using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Match;

/// <summary>Reason a Robot Factory cannot start the next queued Robot build.</summary>
public enum RobotProductionBlockReason
{
    None = 0,
    FactoryNotOperational = 1,
    RobotCapReached = 2,
    InsufficientResources = 3
}

/// <summary>
/// Per-side match state: the Side's Robot and building views. Its reserved Robot cap slots are the
/// match's (running Robot builds); a LAN Guest, whose match runs no production, shows the Host's.
/// </summary>
public sealed class SideState
{
    private readonly List<Robot> _robots = new();
    private readonly List<Building> _buildings = new();
    private readonly SimulationMatch? _simulation;
    private int _replicatedReservedRobotSlots;
    private int _notifiedReservedRobotSlots;

    public event Action<SideState>? RobotCapChanged;

    public SideState(SideId side, SimulationMatch? simulation = null)
    {
        Side = side;
        _simulation = simulation;
    }

    public SideId Side { get; }
    public Building? HQ { get; private set; }
    public IReadOnlyList<Robot> Robots => _robots;
    public IReadOnlyList<Building> Buildings => _buildings;
    public int ReservedRobotSlots => _simulation?.ReservedRobotSlotsOf(Side) ?? _replicatedReservedRobotSlots;
    public int LiveRobotCount => CountLiveRobots();
    public int UsedRobotCap => LiveRobotCount + ReservedRobotSlots;

    public void RegisterBuilding(Building building)
    {
        if (building == null || _buildings.Contains(building))
        {
            return;
        }

        _buildings.Add(building);
        if (building.Type == BuildingType.HQ && (HQ == null || !GodotObject.IsInstanceValid(HQ) || !HQ.IsAlive))
        {
            HQ = building;
        }
    }

    public void UnregisterBuilding(Building building)
    {
        if (building == null)
        {
            return;
        }

        _buildings.Remove(building);
        if (HQ == building)
        {
            HQ = _buildings.Find(static b => b.Type == BuildingType.HQ && !b.IsUnderConstruction)
                ?? _buildings.Find(static b => b.Type == BuildingType.HQ);
        }
    }

    public void RegisterRobot(Robot robot)
    {
        if (robot == null || _robots.Contains(robot))
        {
            return;
        }

        _robots.Add(robot);
        NotifyRobotCapChanged();
    }

    public void UnregisterRobot(Robot robot)
    {
        if (robot == null)
        {
            return;
        }

        if (_robots.Remove(robot))
        {
            NotifyRobotCapChanged();
        }
    }

    /// <summary>
    /// Puts this Side's views back to a keyframe (ADR 0009): its Robots and buildings in the order
    /// they tick. Its Goods and reserved Robot cap slots come back with the simulation's keyframe.
    /// </summary>
    internal void RestoreKeyframe(IEnumerable<Robot> keptRobots, IEnumerable<Building> keptBuildings)
    {
        _robots.Clear();
        _robots.AddRange(keptRobots);
        _buildings.Clear();
        _buildings.AddRange(keptBuildings);
        HQ = _buildings.Find(static b => b.Type == BuildingType.HQ);
        NotifyRobotCapChanged();
    }

    /// <summary>Raises <see cref="RobotCapChanged"/> when a Robot build started or ended since the last time.</summary>
    internal void NotifyIfReservationsMoved()
    {
        if (ReservedRobotSlots != _notifiedReservedRobotSlots)
        {
            NotifyRobotCapChanged();
        }
    }

    public void SetReplicatedReservedRobotSlots(int count)
    {
        int clamped = count < 0 ? 0 : count;
        if (_replicatedReservedRobotSlots == clamped)
        {
            return;
        }

        _replicatedReservedRobotSlots = clamped;
        NotifyRobotCapChanged();
    }

    private void NotifyRobotCapChanged()
    {
        _notifiedReservedRobotSlots = ReservedRobotSlots;
        RobotCapChanged?.Invoke(this);
    }

    private int CountLiveRobots()
    {
        int count = 0;
        for (int i = _robots.Count - 1; i >= 0; i--)
        {
            Robot r = _robots[i];
            if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive)
            {
                _robots.RemoveAt(i);
                continue;
            }

            count++;
        }

        return count;
    }
}
