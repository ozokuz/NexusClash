using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Buildings;

/// <summary>What placing a building on the Build grid would do: refused (and why) or accepted, and where it would stand.</summary>
/// <param name="Rejection">Why it would be refused; <see cref="PlacementRejection.None"/> when accepted.</param>
/// <param name="Position">The footprint centre on the ground.</param>
/// <param name="Placement">The Build grid cells and quarter turn checked: what a place-building order names.</param>
public readonly record struct PlacementCheck(PlacementRejection Rejection, Vector3 Position, BuildPlacement Placement)
{
    private readonly ValueList<EntityId>? _unitsToMove;

    /// <summary>True when something is about to come down there, as far as the Side knows. It may build there all the same, at its own risk (ADR 0054).</summary>
    public bool IsInRing { get; init; }

    public bool IsValid => Rejection == PlacementRejection.None;

    /// <summary>
    /// The Team's Idle Units on the footprint or its clearance ring that step off when the building
    /// is placed (#54), in entity-id order; empty when none stand there or the placement is refused
    /// for another reason than its cost.
    /// </summary>
    public ValueList<EntityId> UnitsToMove
    {
        get => _unitsToMove ?? [];
        init => _unitsToMove = value;
    }
}
