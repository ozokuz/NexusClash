using System;
using System.Collections.Generic;
using System.Numerics;

namespace NexusClash.Simulation.Navigation;

/// <summary>
/// A path over the navmesh as its corners, from the start (snapped onto the navmesh) to the end.
/// <see cref="IsComplete"/> is false when the end can't be reached: the corners then lead to the
/// reachable point nearest the end. No corners means the start or end is nowhere near the navmesh.
/// </summary>
public sealed record NavPath(IReadOnlyList<Vector3> Corners, bool IsComplete)
{
    public static NavPath None { get; } = new(Array.Empty<Vector3>(), false);
}
