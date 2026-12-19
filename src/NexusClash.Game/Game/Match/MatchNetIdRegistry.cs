using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Simulation;

namespace NexusClash.Match;

/// <summary>Tracks NetId assignments and lookups for Robots, buildings, and Deposits in a match.</summary>
internal sealed class MatchNetIdRegistry
{
    private readonly Dictionary<int, Robot> _robotsByNetId = new();
    private readonly Dictionary<int, Building> _buildingsByNetId = new();
    private readonly Dictionary<int, Deposit> _depositsByNetId = new();
    private readonly HashSet<SideId> _sidesWithStartingHqId = new();
    private int _nextNetId = 10;

    /// <summary>The NetId the next new entity gets.</summary>
    public int NextNetId
    {
        get => _nextNetId;
        set => _nextNetId = value;
    }

    public void Reset()
    {
        _nextNetId = 10;
        _sidesWithStartingHqId.Clear();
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
            robot.SetNetId(_nextNetId++);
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
            // Only the starting HQ takes the Side's fixed HQ net ID; a built HQ is an ordinary building.
            bool startingHq = building.Type == BuildingType.HQ && _sidesWithStartingHqId.Add(building.Side);
            building.SetNetId(startingHq ? MatchController.HqNetId(building.Side) : _nextNetId++);
        }
        else if (building.Type == BuildingType.HQ && building.NetId == MatchController.HqNetId(building.Side))
        {
            _sidesWithStartingHqId.Add(building.Side);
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
            deposit.SetNetId(_nextNetId++);
        }

        _depositsByNetId[deposit.NetId] = deposit;
    }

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
