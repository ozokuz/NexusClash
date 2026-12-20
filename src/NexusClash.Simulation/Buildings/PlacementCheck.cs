using System.Numerics;

namespace NexusClash.Simulation.Buildings;

/// <summary>What placing a building on the Build grid would do: refused (and why) or accepted, and where it would stand.</summary>
/// <param name="Rejection">Why it would be refused; <see cref="PlacementRejection.None"/> when accepted.</param>
/// <param name="Position">The footprint centre on the ground.</param>
/// <param name="Placement">The Build grid cells and quarter turn checked: what a place-building order names.</param>
public readonly record struct PlacementCheck(PlacementRejection Rejection, Vector3 Position, BuildPlacement Placement)
{
    public bool IsValid => Rejection == PlacementRejection.None;
}
