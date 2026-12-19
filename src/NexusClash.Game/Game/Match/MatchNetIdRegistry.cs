using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;

namespace NexusClash.Match;

/// <summary>
/// Looks up Robots, buildings and Deposits by NetId. Every NetId is an entity id of the simulation's
/// match: a building's and Deposit's come from the match, and a Robot's is allocated there too
/// (until Robots move in, #16).
/// </summary>
internal sealed class MatchNetIdRegistry
{
    private readonly Dictionary<int, Robot> _robotsByNetId = new();
    private readonly Dictionary<int, Building> _buildingsByNetId = new();
    private readonly Dictionary<int, Deposit> _depositsByNetId = new();
    private Func<int>? _allocate;

    /// <summary>Where new NetIds come from: the simulation's match.</summary>
    public void UseAllocator(Func<int> allocate) => _allocate = allocate;

    public void Reset()
    {
        _robotsByNetId.Clear();
        _buildingsByNetId.Clear();
        _depositsByNetId.Clear();
    }

    public void AssignRobotNetIdIfNeeded(Robot? robot)
    {
        if (robot == null)
        {
            return;
        }

        if (robot.NetId <= 0)
        {
            robot.SetNetId(Allocate());
        }

        _robotsByNetId[robot.NetId] = robot;
    }

    public void AssignBuildingNetIdIfNeeded(Building? building)
    {
        if (building == null)
        {
            return;
        }

        if (building.NetId <= 0)
        {
            building.SetNetId(Allocate());
        }

        _buildingsByNetId[building.NetId] = building;
    }

    public void AssignDepositNetIdIfNeeded(Deposit? deposit)
    {
        if (deposit == null)
        {
            return;
        }

        if (deposit.NetId <= 0)
        {
            deposit.SetNetId(Allocate());
        }

        _depositsByNetId[deposit.NetId] = deposit;
    }

    private int Allocate() => _allocate != null
        ? _allocate()
        : throw new InvalidOperationException("NetIds are allocated by the simulation's match, which doesn't exist yet.");

    public void SetRobot(int netId, Robot robot) => _robotsByNetId[netId] = robot;
    public void SetBuilding(int netId, Building building) => _buildingsByNetId[netId] = building;
    public void SetDeposit(int netId, Deposit deposit) => _depositsByNetId[netId] = deposit;

    public bool RemoveRobot(int netId, out Robot? robot) => _robotsByNetId.Remove(netId, out robot);
    public bool RemoveBuilding(int netId, out Building? building) => _buildingsByNetId.Remove(netId, out building);

    public void UnregisterRobotIfMatches(Robot robot)
    {
        if (robot.NetId > 0 && _robotsByNetId.TryGetValue(robot.NetId, out Robot? mapped) && mapped == robot)
        {
            _robotsByNetId.Remove(robot.NetId);
        }
    }

    public void UnregisterBuildingIfMatches(Building building)
    {
        if (building.NetId > 0 && _buildingsByNetId.TryGetValue(building.NetId, out Building? mapped) && mapped == building)
        {
            _buildingsByNetId.Remove(building.NetId);
        }
    }

    public bool TryGetRobot(int netId, out Robot? robot) => _robotsByNetId.TryGetValue(netId, out robot);
    public bool TryGetBuilding(int netId, out Building? building) => _buildingsByNetId.TryGetValue(netId, out building);
    public bool TryGetDeposit(int netId, out Deposit? deposit) => _depositsByNetId.TryGetValue(netId, out deposit);

    public bool TryGetEntity(int netId, out SideEntity? entity)
    {
        if (_robotsByNetId.TryGetValue(netId, out Robot? robot) && robot != null && GodotObject.IsInstanceValid(robot))
        {
            entity = robot;
            return true;
        }

        if (_buildingsByNetId.TryGetValue(netId, out Building? building) && building != null && GodotObject.IsInstanceValid(building))
        {
            entity = building;
            return true;
        }

        entity = null;
        return false;
    }

    public void CollectRobotNetIdsNotIn(HashSet<int> keepIds, List<int> outRemove)
    {
        outRemove.Clear();
        foreach (KeyValuePair<int, Robot> kv in _robotsByNetId)
        {
            if (!keepIds.Contains(kv.Key))
            {
                outRemove.Add(kv.Key);
            }
        }
    }

    public void CollectBuildingNetIdsNotIn(HashSet<int> keepIds, List<int> outRemove)
    {
        outRemove.Clear();
        foreach (KeyValuePair<int, Building> kv in _buildingsByNetId)
        {
            if (!keepIds.Contains(kv.Key))
            {
                outRemove.Add(kv.Key);
            }
        }
    }
}
