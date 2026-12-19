using System.Collections.Generic;
using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Systems.Goods;

namespace NexusClash.Match;

/// <summary>Reason a Robot Factory cannot start the next queued Robot build.</summary>
public enum RobotProductionBlockReason
{
    None = 0,
    FactoryNotOperational = 1,
    RobotCapReached = 2,
    InsufficientResources = 3
}

/// <summary>Per-side match state owning Stockpile, active Robots, buildings, and reserved Robot cap slots.</summary>
public sealed class SideState
{
    private readonly List<Robot> robots = new();
    private readonly List<Building> buildings = new();
    private int reservedRobotSlots;

    public event Action<SideState>? RobotCapChanged;

    public SideState(SideId side, GoodAmounts startingStockpile)
    {
        Side = side;
        Stockpile = new Stockpile(startingStockpile);
    }

    public SideId Side { get; }
    public Stockpile Stockpile { get; }
    public Building? HQ { get; private set; }
    public IReadOnlyList<Robot> Robots => robots;
    public IReadOnlyList<Building> Buildings => buildings;
    public int ReservedRobotSlots => reservedRobotSlots;
    public int LiveRobotCount => CountLiveRobots();
    public int UsedRobotCap => LiveRobotCount + reservedRobotSlots;

    public void RegisterBuilding(Building building)
    {
        if (building == null || buildings.Contains(building))
        {
            return;
        }

        buildings.Add(building);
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

        buildings.Remove(building);
        if (HQ == building)
        {
            HQ = buildings.Find(static b => b.Type == BuildingType.HQ && !b.IsUnderConstruction)
                ?? buildings.Find(static b => b.Type == BuildingType.HQ);
        }
    }

    public void RegisterRobot(Robot robot)
    {
        if (robot == null || robots.Contains(robot))
        {
            return;
        }

        robots.Add(robot);
        RobotCapChanged?.Invoke(this);
    }

    public void UnregisterRobot(Robot robot)
    {
        if (robot == null)
        {
            return;
        }

        if (robots.Remove(robot))
        {
            RobotCapChanged?.Invoke(this);
        }
    }

    /// <summary>Adds this Side's Stockpile and reserved Robot cap slots to the state hash.</summary>
    public void AppendStateHash(StateHasher hasher)
    {
        GoodAmounts amounts = Stockpile.Amounts;
        hasher.Add(amounts.Wood);
        hasher.Add(amounts.Ore);
        hasher.Add(amounts.Crystal);
        hasher.Add(amounts.Metal);
        hasher.Add(amounts.Ammo);
        hasher.Add(reservedRobotSlots);
    }

    /// <summary>
    /// Puts this Side back to a keyframe (ADR 0009): its Stockpile, reserved Robot cap slots and its
    /// Robots and buildings in the order they tick.
    /// </summary>
    internal void RestoreKeyframe(GoodAmounts stockpile, int reservedSlots, IEnumerable<Robot> keptRobots, IEnumerable<Building> keptBuildings)
    {
        robots.Clear();
        robots.AddRange(keptRobots);
        buildings.Clear();
        buildings.AddRange(keptBuildings);
        HQ = buildings.Find(static b => b.Type == BuildingType.HQ);
        reservedRobotSlots = reservedSlots;
        Stockpile.Reset(stockpile);
        RobotCapChanged?.Invoke(this);
    }

    public bool CanReserveRobotSlot(int maxRobots)
    {
        return UsedRobotCap < maxRobots;
    }

    public bool TryReserveRobotProduction(GoodAmounts cost, int maxRobots, out RobotProductionBlockReason blockReason)
    {
        if (UsedRobotCap >= maxRobots)
        {
            blockReason = RobotProductionBlockReason.RobotCapReached;
            return false;
        }

        if (!Stockpile.TrySpend(cost))
        {
            blockReason = RobotProductionBlockReason.InsufficientResources;
            return false;
        }

        reservedRobotSlots++;
        blockReason = RobotProductionBlockReason.None;
        RobotCapChanged?.Invoke(this);
        return true;
    }

    public void CompleteRobotReservation(Robot spawnedRobot)
    {
        if (reservedRobotSlots > 0)
        {
            reservedRobotSlots--;
        }

        if (spawnedRobot != null && !robots.Contains(spawnedRobot))
        {
            robots.Add(spawnedRobot);
        }

        RobotCapChanged?.Invoke(this);
    }

    public void ReleaseRobotReservation()
    {
        if (reservedRobotSlots <= 0)
        {
            return;
        }

        reservedRobotSlots--;
        RobotCapChanged?.Invoke(this);
    }

    public void SetReplicatedReservedRobotSlots(int count)
    {
        int clamped = count < 0 ? 0 : count;
        if (reservedRobotSlots == clamped)
        {
            return;
        }

        reservedRobotSlots = clamped;
        RobotCapChanged?.Invoke(this);
    }

    private int CountLiveRobots()
    {
        int count = 0;
        for (int i = robots.Count - 1; i >= 0; i--)
        {
            Robot r = robots[i];
            if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive)
            {
                robots.RemoveAt(i);
                continue;
            }

            count++;
        }

        return count;
    }
}
