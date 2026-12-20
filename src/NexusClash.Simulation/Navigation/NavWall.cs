using System.Numerics;

namespace NexusClash.Simulation.Navigation;

/// <summary>
/// An edge of the navmesh's walkable ground, from <see cref="Start"/> to <see cref="End"/>, with
/// the walkable side on its right seen from above with X right and Z up: the winding RVO2 gives
/// obstacles, so blocked ground runs counter-clockwise.
/// </summary>
public readonly record struct NavWall(Vector3 Start, Vector3 End);
