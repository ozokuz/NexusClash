using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Robots;
using NexusClash.Simulation.Matches;

namespace NexusClash.Match;

/// <summary>
/// The nodes drawing the match's Robots, buildings and Deposits, by entity id. The match hands out
/// every id; a node is listed here once it draws one.
/// </summary>
internal sealed class EntityViews
{
    private readonly Dictionary<EntityId, Robot> _robots = new();
    private readonly Dictionary<EntityId, Building> _buildings = new();
    private readonly Dictionary<EntityId, Deposit> _deposits = new();

    public IEnumerable<EntityId> RobotIds => _robots.Keys;
    public IEnumerable<EntityId> BuildingIds => _buildings.Keys;

    public void Clear()
    {
        _robots.Clear();
        _buildings.Clear();
        _deposits.Clear();
    }

    public void Add(Robot robot) => _robots[robot.Id] = robot;
    public void Add(Building building) => _buildings[building.Id] = building;
    public void Add(Deposit deposit) => _deposits[deposit.Id] = deposit;

    public bool RemoveRobot(EntityId id, [NotNullWhen(true)] out Robot? robot) => _robots.Remove(id, out robot);
    public bool RemoveBuilding(EntityId id, [NotNullWhen(true)] out Building? building) => _buildings.Remove(id, out building);

    /// <summary>Stops listing <paramref name="entity"/> when it is the node listed under its id.</summary>
    public void Remove(SideEntity entity)
    {
        if (entity is Robot robot && _robots.TryGetValue(robot.Id, out Robot? listed) && listed == robot)
        {
            _robots.Remove(robot.Id);
        }
        else if (entity is Building building && _buildings.TryGetValue(building.Id, out Building? listedBuilding) && listedBuilding == building)
        {
            _buildings.Remove(building.Id);
        }
    }

    public bool TryGetRobot(EntityId id, [NotNullWhen(true)] out Robot? robot) => TryGetLive(_robots, id, out robot);
    public bool TryGetBuilding(EntityId id, [NotNullWhen(true)] out Building? building) => TryGetLive(_buildings, id, out building);
    public bool TryGetDeposit(EntityId id, [NotNullWhen(true)] out Deposit? deposit) => TryGetLive(_deposits, id, out deposit);

    public bool TryGetEntity(EntityId id, [NotNullWhen(true)] out SideEntity? entity)
    {
        if (TryGetRobot(id, out Robot? robot))
        {
            entity = robot;
            return true;
        }

        bool found = TryGetBuilding(id, out Building? building);
        entity = building;
        return found;
    }

    private static bool TryGetLive<T>(Dictionary<EntityId, T> views, EntityId id, [NotNullWhen(true)] out T? view) where T : GodotObject
    {
        if (views.TryGetValue(id, out view) && view != null && GodotObject.IsInstanceValid(view))
        {
            return true;
        }

        view = null;
        return false;
    }
}
