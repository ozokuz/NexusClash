using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Navigation;

/// <summary>
/// Pathfinding over a Map's walkable ground (ADR 0012). Footprints are pushed in by entity id and
/// take effect together at <see cref="ApplyChanges"/>, so a tick's placements and removals cost one
/// rebuild of the affected tiles and one <see cref="NavigationVersion"/> bump. The navmesh is a
/// pure function of the Map and the current footprints: the order footprints were pushed in, and
/// whether they arrived one by one or through <see cref="Restore"/>, never changes a path.
/// </summary>
public interface IPathfinder
{
    /// <summary>Goes up by one each time <see cref="ApplyChanges"/> changes the navmesh; Units repath when it moves.</summary>
    int NavigationVersion { get; }

    /// <summary>The footprints in the navmesh (or waiting for <see cref="ApplyChanges"/>), by entity id.</summary>
    IReadOnlyDictionary<EntityId, NavFootprint> Footprints { get; }

    /// <summary>Another number whenever <see cref="Footprints"/> may differ from before: whoever works something out from them does it again only then. No state.</summary>
    int FootprintsVersion { get; }

    /// <summary>
    /// The entity ids whose footprints were removed since the last <see cref="ApplyChanges"/>: still
    /// in the navmesh until then, in id order.
    /// </summary>
    IReadOnlyCollection<EntityId> PendingRemovals { get; }

    /// <summary>The path from <paramref name="from"/> to <paramref name="to"/>, both snapped onto the navmesh.</summary>
    /// <param name="closed">Whose shut ways are closed to whoever asks: bit n for those with <see cref="NavFootprint.Keeper"/> n. The bits above those of all keepers are for ground that a clock has closed and that is open to whoever asks.</param>
    NavPath FindPath(Vector3 from, Vector3 to, ushort closed = 0);

    /// <summary>
    /// The number of the part of the navmesh that <paramref name="point"/> lies on: a path between two points with the same number is always complete.
    /// 0 when it isn't known. A number means nothing once the navmesh has changed.
    /// </summary>
    int IslandAt(Vector3 point, ushort closed = 0);

    /// <summary>
    /// False when no path from the part of the navmesh numbered <paramref name="island"/> (<see cref="IslandAt"/>) can end within <paramref name="distance"/>
    /// of <paramref name="point"/> across the ground, as none of that part lies there. True promises nothing: only a search tells where a path to another part ends.
    /// </summary>
    bool MayEndNear(int island, Vector3 point, float distance, ushort closed = 0);

    /// <summary>
    /// The point on the navmesh nearest <paramref name="point"/>, searching up to
    /// <paramref name="halfExtents"/> away along each axis (a default reach when null); false when there is none.
    /// </summary>
    bool TryFindNearestPoint(Vector3 point, out Vector3 nearest, Vector3? halfExtents = null, ushort closed = 0);

    /// <summary>
    /// True when a Unit can walk straight from <paramref name="from"/> to <paramref name="to"/> on the
    /// navmesh, ending within a few centimetres of <paramref name="to"/>. False when an edge of the
    /// navmesh (a footprint, a cliff) stands across the way, or nothing is near <paramref name="from"/>.
    /// A walk that runs along an edge, as a Unit pressed against a wall slides along it, is walkable.
    /// </summary>
    bool IsStraightWalkable(Vector3 from, Vector3 to, ushort closed = 0);

    /// <summary>
    /// The edges of the Map's own walkable ground (Cliffs, the Map's edge, Obstacles), eroded by the agent radius
    /// at bake, without any footprint: they change only with <see cref="SetOpened"/>. Each runs with walkable ground on its right
    /// going from <see cref="NavWall.Start"/> to <see cref="NavWall.End"/> (X right, Z up), in a fixed order.
    /// </summary>
    IReadOnlyList<NavWall> TerrainWalls { get; }

    /// <summary>Adds the footprint for <paramref name="entityId"/>, or moves it to the new footprint.</summary>
    void SetFootprint(EntityId entityId, NavFootprint footprint);

    /// <summary>Removes the footprint for <paramref name="entityId"/>; false when it had none.</summary>
    bool RemoveFootprint(EntityId entityId);

    /// <summary>
    /// Says which ground that the Map's Obstacles covered is walkable now, as they are gone: all of it each time, flat and level with what is round it.
    /// It counts from <see cref="ApplyChanges"/> or <see cref="Restore"/> on.
    /// </summary>
    void SetOpened(IReadOnlyList<NavFootprint> grounds);

    /// <summary>
    /// Closes the timed ground with these marks to everybody and opens the rest (<see cref="MapGeneration.MapTerrain.MarkAt(int)"/>, ADR 0053). It counts at once, rebuilds nothing, and bumps
    /// <see cref="NavigationVersion"/> when it changed something. Call it before <see cref="Restore"/>, which puts the version back.
    /// </summary>
    void CloseTimedGround(int marks);

    /// <summary>
    /// Rebuilds the tiles the footprint changes since the last call touch and bumps
    /// <see cref="NavigationVersion"/> once; does nothing when nothing changed.
    /// </summary>
    void ApplyChanges();

    /// <summary>
    /// Replaces every footprint and the navigation version with restored ones (a keyframe) and
    /// rebuilds the navmesh from them, as if built from scratch (an implementation may rebuild only
    /// what the restored footprints change). The navmesh is built with
    /// <paramref name="pendingRemovals"/> too, then those are removed again to wait for
    /// <see cref="ApplyChanges"/>, as they did when the keyframe was taken.
    /// </summary>
    void Restore(
        IEnumerable<KeyValuePair<EntityId, NavFootprint>> footprints,
        IEnumerable<KeyValuePair<EntityId, NavFootprint>> pendingRemovals,
        int navigationVersion);
}
