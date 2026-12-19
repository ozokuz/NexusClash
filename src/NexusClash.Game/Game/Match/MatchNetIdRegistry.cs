using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;

namespace NexusClash.Match;

/// <summary>Tracks NetId assignments and lookups for Robots, buildings, and Deposits in a match.</summary>
internal sealed class MatchNetIdRegistry
{
    private readonly Dictionary<int, Robot> robotsByNetId = new();
    private readonly Dictionary<int, Building> buildingsByNetId = new();
    private readonly Dictionary<int, Deposit> depositsByNetId = new();
    private readonly HashSet<SideId> sidesWithStartingHqId = new();
    private int nextNetId = 10;

    /// <summary>The NetId the next new entity gets.</summary>
    public int NextNetId
    {
        get => nextNetId;
        set => nextNetId = value;
    }

    public void Reset()
    {
        nextNetId = 10;
        sidesWithStartingHqId.Clear();
        robotsByNetId.Clear();
        buildingsByNetId.Clear();
        depositsByNetId.Clear();
    }

    public void AssignRobotNetIdIfNeeded(Robot? robot)
    {
        if (robot == null)
        {
            return;
        }

        if (robot.NetId <= 0)
        {
            robot.SetNetId(nextNetId++);
        }

        robotsByNetId[robot.NetId] = robot;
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
            bool startingHq = building.Type == BuildingType.HQ && sidesWithStartingHqId.Add(building.Side);
            building.SetNetId(startingHq ? MatchController.HqNetId(building.Side) : nextNetId++);
        }
        else if (building.Type == BuildingType.HQ && building.NetId == MatchController.HqNetId(building.Side))
        {
            sidesWithStartingHqId.Add(building.Side);
        }

        buildingsByNetId[building.NetId] = building;
    }

    public void AssignDepositNetIdIfNeeded(Deposit? deposit)
    {
        if (deposit == null)
        {
            return;
        }

        if (deposit.NetId <= 0)
        {
            deposit.SetNetId(nextNetId++);
        }

        depositsByNetId[deposit.NetId] = deposit;
    }

    public void SetRobot(int netId, Robot robot) => robotsByNetId[netId] = robot;
    public void SetBuilding(int netId, Building building) => buildingsByNetId[netId] = building;
    public void SetDeposit(int netId, Deposit deposit) => depositsByNetId[netId] = deposit;

    public bool RemoveRobot(int netId, out Robot? robot) => robotsByNetId.Remove(netId, out robot);
    public bool RemoveBuilding(int netId, out Building? building) => buildingsByNetId.Remove(netId, out building);

    public void UnregisterRobotIfMatches(Robot robot)
    {
        if (robot.NetId > 0 && robotsByNetId.TryGetValue(robot.NetId, out Robot? mapped) && mapped == robot)
        {
            robotsByNetId.Remove(robot.NetId);
        }
    }

    public void UnregisterBuildingIfMatches(Building building)
    {
        if (building.NetId > 0 && buildingsByNetId.TryGetValue(building.NetId, out Building? mapped) && mapped == building)
        {
            buildingsByNetId.Remove(building.NetId);
        }
    }

    public bool TryGetRobot(int netId, out Robot? robot) => robotsByNetId.TryGetValue(netId, out robot);
    public bool TryGetBuilding(int netId, out Building? building) => buildingsByNetId.TryGetValue(netId, out building);
    public bool TryGetDeposit(int netId, out Deposit? deposit) => depositsByNetId.TryGetValue(netId, out deposit);

    public bool TryGetEntity(int netId, out SideEntity? entity)
    {
        if (robotsByNetId.TryGetValue(netId, out Robot? robot) && robot != null && GodotObject.IsInstanceValid(robot))
        {
            entity = robot;
            return true;
        }

        if (buildingsByNetId.TryGetValue(netId, out Building? building) && building != null && GodotObject.IsInstanceValid(building))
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
        foreach (KeyValuePair<int, Robot> kv in robotsByNetId)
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
        foreach (KeyValuePair<int, Building> kv in buildingsByNetId)
        {
            if (!keepIds.Contains(kv.Key))
            {
                outRemove.Add(kv.Key);
            }
        }
    }
}
