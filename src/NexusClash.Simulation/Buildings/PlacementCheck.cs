using System.Numerics;

namespace NexusClash.Simulation.Buildings;

/// <summary>What placing a building at a point would do: refused (and why) or accepted, at the point snapped onto the ground.</summary>
/// <param name="Rejection">Why it would be refused; <see cref="PlacementRejection.None"/> when accepted.</param>
/// <param name="Position">The footprint centre on the ground.</param>
public readonly record struct PlacementCheck(PlacementRejection Rejection, Vector3 Position)
{
    public bool IsValid => Rejection == PlacementRejection.None;
}
