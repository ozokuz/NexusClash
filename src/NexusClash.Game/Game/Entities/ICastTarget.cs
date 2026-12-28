using Godot;
using NexusClash.Simulation.Matches;

namespace NexusClash.Entities;

/// <summary>What an ability can be cast on: a Unit, a building or a Deposit.</summary>
public interface ICastTarget
{
    EntityId Id { get; }

    Vector3 GlobalPosition { get; }

    /// <summary>The nearest point of its footprint to <paramref name="fromWorldPosition"/>.</summary>
    Vector3 GetClosestEdgePoint(Vector3 fromWorldPosition);
}
