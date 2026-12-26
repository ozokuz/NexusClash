using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>The real pathfinder of a match, counting the paths it is asked for.</summary>
internal sealed class CountingPathfinder(IPathfinder inner) : IPathfinder
{
    /// <summary>The path searches since the start, or since a test set it back.</summary>
    public int Searches { get; set; }

    public int NavigationVersion => inner.NavigationVersion;

    public IReadOnlyDictionary<EntityId, NavFootprint> Footprints => inner.Footprints;

    public IReadOnlyCollection<EntityId> PendingRemovals => inner.PendingRemovals;

    public IReadOnlyList<NavWall> TerrainWalls => inner.TerrainWalls;

    public NavPath FindPath(Vector3 from, Vector3 to)
    {
        Searches++;
        return inner.FindPath(from, to);
    }

    public int IslandAt(Vector3 point) => inner.IslandAt(point);

    public bool TryFindNearestPoint(Vector3 point, out Vector3 nearest, Vector3? halfExtents = null) =>
        inner.TryFindNearestPoint(point, out nearest, halfExtents);

    public bool IsStraightWalkable(Vector3 from, Vector3 to) => inner.IsStraightWalkable(from, to);

    public void SetFootprint(EntityId entityId, NavFootprint footprint) => inner.SetFootprint(entityId, footprint);

    public bool RemoveFootprint(EntityId entityId) => inner.RemoveFootprint(entityId);

    public void ApplyChanges() => inner.ApplyChanges();

    public void Restore(
        IEnumerable<KeyValuePair<EntityId, NavFootprint>> footprints,
        IEnumerable<KeyValuePair<EntityId, NavFootprint>> pendingRemovals,
        int navigationVersion) => inner.Restore(footprints, pendingRemovals, navigationVersion);
}
