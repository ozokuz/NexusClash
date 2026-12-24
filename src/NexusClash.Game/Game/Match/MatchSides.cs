using System.Collections.Generic;
using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;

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
    private int _replicatedReservedRobotSlots;
    private int _notifiedReservedRobotSlots;

    /// <summary>Raised when the Robot cap or what counts against it changed.</summary>
    public event Action<SideState>? RobotCapChanged;

    public SideState(SideId side)
    {
        Side = side;
    }

    public SideId Side { get; }
    public Building? HQ { get; private set; }
    public IReadOnlyList<Robot> Robots => _robots;
    public IReadOnlyList<Building> Buildings => _buildings;
    /// <summary>Robot cap slots held by builds under way, from the match view (its Robot count less the live Robots); 0 to another Side.</summary>
    public int ReservedRobotSlots => _replicatedReservedRobotSlots;
    public int LiveRobotCount => CountLiveRobots();

    /// <summary>The most Robots the Side may have, its Faction's cap, from the match view; 0 before the first view.</summary>
    public int RobotCap { get; private set; }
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

    /// <summary>Stops listing <paramref name="entity"/>'s node, without the Robot cap event: a restore takes it away.</summary>
    internal void Unlist(Entities.SideEntity entity)
    {
        if (entity is Robot robot)
        {
            _robots.Remove(robot);
        }
        else if (entity is Building building)
        {
            UnregisterBuilding(building);
        }
    }

    /// <summary>
    /// Lists the Robots and buildings by entity id, the order the match ticks them, after a restore
    /// added nodes; raises <see cref="RobotCapChanged"/> as the cap may have moved.
    /// </summary>
    internal void SortById()
    {
        _robots.Sort(static (a, b) => a.Id.CompareTo(b.Id));
        _buildings.Sort(static (a, b) => a.Id.CompareTo(b.Id));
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

    /// <summary>Shows the Robot cap the match view gives the Side.</summary>
    internal void SetRobotCap(int cap)
    {
        if (RobotCap != cap)
        {
            RobotCap = cap;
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
