using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Matches;

namespace NexusClash.Match;

/// <summary>
/// The nodes drawing the match's Units, buildings and Deposits, by entity id. The match hands out
/// every id; a node is listed here once it draws one.
/// </summary>
internal sealed class EntityViews
{
    private readonly Dictionary<EntityId, Unit> _units = new();
    private readonly Dictionary<EntityId, Building> _buildings = new();
    private readonly Dictionary<EntityId, Deposit> _deposits = new();

    public IEnumerable<EntityId> UnitIds => _units.Keys;
    public IEnumerable<EntityId> BuildingIds => _buildings.Keys;

    public void Clear()
    {
        _units.Clear();
        _buildings.Clear();
        _deposits.Clear();
    }

    public void Add(Unit unit) => _units[unit.Id] = unit;
    public void Add(Building building) => _buildings[building.Id] = building;
    public void Add(Deposit deposit) => _deposits[deposit.Id] = deposit;

    public bool RemoveUnit(EntityId id, [NotNullWhen(true)] out Unit? unit) => _units.Remove(id, out unit);
    public bool RemoveBuilding(EntityId id, [NotNullWhen(true)] out Building? building) => _buildings.Remove(id, out building);

    /// <summary>Stops listing <paramref name="entity"/> when it is the node listed under its id.</summary>
    public void Remove(SideEntity entity)
    {
        if (entity is Unit unit && _units.TryGetValue(unit.Id, out Unit? listed) && listed == unit)
        {
            _units.Remove(unit.Id);
        }
        else if (entity is Building building && _buildings.TryGetValue(building.Id, out Building? listedBuilding) && listedBuilding == building)
        {
            _buildings.Remove(building.Id);
        }
    }

    /// <summary>Stops listing <paramref name="deposit"/>, which leaves the match before Godot frees its node.</summary>
    public void Remove(Deposit deposit)
    {
        if (_deposits.TryGetValue(deposit.Id, out Deposit? listed) && listed == deposit)
        {
            _deposits.Remove(deposit.Id);
        }
    }

    public bool TryGetUnit(EntityId id, [NotNullWhen(true)] out Unit? unit) => TryGetLive(_units, id, out unit);
    public bool TryGetBuilding(EntityId id, [NotNullWhen(true)] out Building? building) => TryGetLive(_buildings, id, out building);
    public bool TryGetDeposit(EntityId id, [NotNullWhen(true)] out Deposit? deposit) => TryGetLive(_deposits, id, out deposit);

    public bool TryGetEntity(EntityId id, [NotNullWhen(true)] out SideEntity? entity)
    {
        if (TryGetUnit(id, out Unit? unit))
        {
            entity = unit;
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
