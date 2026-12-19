using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Match;

/// <summary>
/// The match's pathfinder (ADR 0012), built from the Map's terrain. Only the simulation's match
/// changes it: it pushes every building's, Construction site's and Deposit's footprint in under
/// its entity id. The game reads it to sample points and draw paths.
/// </summary>
public sealed partial class MatchController
{
    private IPathfinder? _pathfinder;

    /// <summary>The match's pathfinder; null before the match has a Map.</summary>
    public IPathfinder? Pathfinder => _pathfinder;

    /// <summary>How many times navigation has changed in this match; Robots re-path when it moves.</summary>
    public int NavigationVersion => _pathfinder?.NavigationVersion ?? 0;

    /// <summary>
    /// The point on the navmesh nearest <paramref name="point"/> within
    /// <paramref name="maxDistance"/> across the ground; false without a pathfinder or nearby navmesh.
    /// </summary>
    public bool TrySampleNavigation(Vector3 point, float maxDistance, out Vector3 sampled)
    {
        return MoveToTarget.TrySampleNavMesh(_pathfinder, point, maxDistance, out sampled);
    }
}
