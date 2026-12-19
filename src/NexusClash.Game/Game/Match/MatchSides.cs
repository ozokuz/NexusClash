using System.Collections.Generic;
using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;

namespace NexusClash.Match;

/// <summary>Reason a Robot Factory cannot start the next queued Robot build.</summary>
public enum RobotProductionBlockReason
{
    None = 0,
    FactoryNotOperational = 1,
    RobotCapReached = 2,
    InsufficientResources = 3
}

/// <summary>Per-side match state owning active Robots, buildings, and reserved Robot cap slots.</summary>
public sealed class SideState
{
    private readonly List<Robot> _robots = new();
    private readonly List<Building> _buildings = new();
    private int _reservedRobotSlots;

    public event Action<SideState>? RobotCapChanged;

    public SideState(SideId side)
    {
        Side = side;
    }

    public SideId Side { get; }
    public Building? HQ { get; private set; }
    public IReadOnlyList<Robot> Robots => _robots;
    public IReadOnlyList<Building> Buildings => _buildings;
    public int ReservedRobotSlots => _reservedRobotSlots;
    public int LiveRobotCount => CountLiveRobots();
    public int UsedRobotCap => LiveRobotCount + _reservedRobotSlots;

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
        RobotCapChanged?.Invoke(this);
    }

    public void UnregisterRobot(Robot robot)
    {
        if (robot == null)
        {
            return;
        }

        if (_robots.Remove(robot))
        {
            RobotCapChanged?.Invoke(this);
        }
    }

    /// <summary>Adds this Side's reserved Robot cap slots to the state hash; its Goods are the simulation's.</summary>
    public void AppendStateHash(StateHasher hasher)
    {
        hasher.Add(_reservedRobotSlots);
    }

    /// <summary>
    /// Puts this Side back to a keyframe (ADR 0009): its reserved Robot cap slots and its Robots and
    /// buildings in the order they tick. Its Goods come back with the simulation's keyframe.
    /// </summary>
    internal void RestoreKeyframe(int reservedSlots, IEnumerable<Robot> keptRobots, IEnumerable<Building> keptBuildings)
    {
        _robots.Clear();
        _robots.AddRange(keptRobots);
        _buildings.Clear();
        _buildings.AddRange(keptBuildings);
        HQ = _buildings.Find(static b => b.Type == BuildingType.HQ);
        _reservedRobotSlots = reservedSlots;
        RobotCapChanged?.Invoke(this);
    }

    public bool CanReserveRobotSlot(int maxRobots)
    {
        return UsedRobotCap < maxRobots;
    }

    /// <summary>Reserves a Robot cap slot and charges <paramref name="cost"/> through <paramref name="goods"/> at <paramref name="context"/>.</summary>
    public bool TryReserveRobotProduction(
        ILogistics goods, GoodsContext context, GoodAmounts cost, int maxRobots, out RobotProductionBlockReason blockReason)
    {
        if (UsedRobotCap >= maxRobots)
        {
            blockReason = RobotProductionBlockReason.RobotCapReached;
            return false;
        }

        if (!goods.TryCharge(Side, context, cost))
        {
            blockReason = RobotProductionBlockReason.InsufficientResources;
            return false;
        }

        _reservedRobotSlots++;
        blockReason = RobotProductionBlockReason.None;
        RobotCapChanged?.Invoke(this);
        return true;
    }

    public void CompleteRobotReservation(Robot spawnedRobot)
    {
        if (_reservedRobotSlots > 0)
        {
            _reservedRobotSlots--;
        }

        if (spawnedRobot != null && !_robots.Contains(spawnedRobot))
        {
            _robots.Add(spawnedRobot);
        }

        RobotCapChanged?.Invoke(this);
    }

    public void ReleaseRobotReservation()
    {
        if (_reservedRobotSlots <= 0)
        {
            return;
        }

        _reservedRobotSlots--;
        RobotCapChanged?.Invoke(this);
    }

    public void SetReplicatedReservedRobotSlots(int count)
    {
        int clamped = count < 0 ? 0 : count;
        if (_reservedRobotSlots == clamped)
        {
            return;
        }

        _reservedRobotSlots = clamped;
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
