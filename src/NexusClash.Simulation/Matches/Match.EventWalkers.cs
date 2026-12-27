using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>The neutral people and beasts that the open Map event sent out. They follow a <see cref="NeutralGoal"/> as all that is neutral does, are seen through any fog, and leave when it closes.</summary>
public sealed partial class Match
{
    /// <summary>How far from the wanted place one may start, in metres.</summary>
    private const float WalkerSampleDistance = 8f;

    private readonly List<EntityId> _eventWalkers = [];

    Vector3? IEventHost.HomeOf(SideId side)
    {
        if (_buildingsById.TryGetValue(StartingHqOf(side), out BuildingState? first) && first.Side == side && first.IsAlive)
        {
            return first.Position;
        }

        return _buildings.Find(building => building.Side == side && building.IsAlive && Definitions.GetBuilding(building.Definition).IsHq)?.Position;
    }

    EntityId IEventHost.SendOut(DefinitionId definition, Vector3 from)
    {
        TrySampleNavMesh(from, WalkerSampleDistance, out Vector3 place);
        EntityId walker = SpawnNeutral(definition, place, NeutralGoal.Stand());
        (_hosted != null && _hosted == _leftOpen && _long != null ? _long.LeftWalkers : _eventWalkers).Add(walker);
        return walker;
    }

    void IEventHost.Direct(EntityId walker, NeutralGoal goal)
    {
        if (_unitsById.TryGetValue(walker, out UnitState? unit))
        {
            unit.Neutral!.Follow(goal, unit.Position);
        }
    }

    Vector3? IEventHost.PlaceOf(EntityId walker) => _unitsById.TryGetValue(walker, out UnitState? unit) && unit.IsAlive ? unit.Position : null;

    bool IEventHost.IsInside(EntityId walker) => _unitsInside.Exists(unit => unit.Id == walker && unit.IsAlive);

    void IEventHost.SendAway(EntityId walker)
    {
        if (_unitsById.TryGetValue(walker, out UnitState? unit))
        {
            unit.Mover.Disable(this);
            _units.Remove(unit);
            _unitsById.Remove(walker);
        }

        _eventWalkers.Remove(walker);
        _long?.LeftWalkers.Remove(walker);
    }

    private void SendWalkersAway(List<EntityId> walkers)
    {
        foreach (EntityId walker in walkers.ToArray())
        {
            ((IEventHost)this).SendAway(walker);
        }
    }
}
