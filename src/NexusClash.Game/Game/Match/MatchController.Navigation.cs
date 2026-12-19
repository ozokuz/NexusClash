using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Robots;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Navigation;
using NexusClash.World;

namespace NexusClash.Match;

/// <summary>
/// The match's pathfinder (ADR 0012): built from the Map's terrain. The simulation's match puts its
/// buildings' footprints in under their entity ids; every other <see cref="NavigationFootprint"/> in
/// <see cref="ArenaBuilder.NavSourceGroup"/> (Deposits, staged terrain) is pushed in under a negative
/// key when navigation syncs. Robots, the Robot Factory and building placement path through it.
/// </summary>
public sealed partial class MatchController
{
    private readonly Dictionary<ulong, EntityId> _obstacleKeys = new();
    private readonly HashSet<EntityId> _liveObstacleKeys = new();
    private readonly List<EntityId> _staleObstacleKeys = new();
    private IPathfinder? _pathfinder;
    private int _nextObstacleKey = -1;
    private bool _deferNavigationSync;
    private bool _pendingNavigationSync;

    /// <summary>The match's pathfinder; null before the match has a Map.</summary>
    public IPathfinder? Pathfinder => _pathfinder;

    /// <summary>How many times navigation has changed in this match; Robots re-path when it moves.</summary>
    public int NavigationVersion => _pathfinder?.NavigationVersion ?? 0;

    /// <summary>
    /// Pushes every footprint that blocks navigation now into the pathfinder and rebuilds the
    /// tiles that changed, so path queries see them at once; moving Robots re-path on their next
    /// movement tick.
    /// </summary>
    public void SyncNavigation()
    {
        if (_deferNavigationSync)
        {
            _pendingNavigationSync = true;
            return;
        }

        if (_pathfinder == null || !IsInsideTree())
        {
            return;
        }

        _liveObstacleKeys.Clear();
        foreach (NavigationFootprint footprint in BlockingFootprints())
        {
            ulong instanceId = footprint.GetInstanceId();
            if (!_obstacleKeys.TryGetValue(instanceId, out EntityId key))
            {
                key = new EntityId(_nextObstacleKey--);
                _obstacleKeys[instanceId] = key;
            }

            _liveObstacleKeys.Add(key);
            NavObstacle obstacle = footprint.ToObstacle();
            if (!_pathfinder.Obstacles.TryGetValue(key, out NavObstacle current) || current != obstacle)
            {
                _pathfinder.SetObstacle(key, obstacle);
            }
        }

        _staleObstacleKeys.Clear();
        foreach (EntityId key in _pathfinder.Obstacles.Keys)
        {
            // Positive keys are the match's buildings.
            if (key.Value < 0 && !_liveObstacleKeys.Contains(key))
            {
                _staleObstacleKeys.Add(key);
            }
        }

        foreach (EntityId key in _staleObstacleKeys)
        {
            _pathfinder.RemoveObstacle(key);
        }

        _pathfinder.ApplyChanges();
    }

    /// <summary>
    /// The point on the navmesh nearest <paramref name="point"/> within
    /// <paramref name="maxDistance"/> across the ground; false without a pathfinder or nearby navmesh.
    /// </summary>
    public bool TrySampleNavigation(Vector3 point, float maxDistance, out Vector3 sampled)
    {
        return MoveToTarget.TrySampleNavMesh(_pathfinder, point, maxDistance, out sampled);
    }

    internal void BeginNavigationSyncBatch()
    {
        _deferNavigationSync = true;
    }

    internal void EndNavigationSyncBatch()
    {
        _deferNavigationSync = false;
        if (_pendingNavigationSync)
        {
            _pendingNavigationSync = false;
            SyncNavigation();
        }
    }

    /// <summary>Rebuilds the navmesh from the match's buildings and the footprints in the scene with a keyframe's navigation version.</summary>
    private void RestoreNavigation(int navigationVersion)
    {
        if (_pathfinder == null)
        {
            return;
        }

        _obstacleKeys.Clear();
        _nextObstacleKey = -1;
        List<KeyValuePair<EntityId, NavObstacle>> obstacles = _simulation != null
            ? RestoredObstacles(_simulation)
            : new List<KeyValuePair<EntityId, NavObstacle>>();
        if (IsInsideTree())
        {
            foreach (NavigationFootprint footprint in BlockingFootprints())
            {
                EntityId key = new(_nextObstacleKey--);
                _obstacleKeys[footprint.GetInstanceId()] = key;
                obstacles.Add(new KeyValuePair<EntityId, NavObstacle>(key, footprint.ToObstacle()));
            }
        }

        // The match restored its buildings' waiting removals: the rebuild keeps them waiting.
        List<KeyValuePair<EntityId, NavObstacle>> pending = new();
        foreach (EntityId id in _pathfinder.PendingRemovals)
        {
            if (_simulation != null && _simulation.TryGetBuilding(id, out Simulation.Buildings.BuildingState? building))
            {
                pending.Add(new KeyValuePair<EntityId, NavObstacle>(id, building.Obstacle));
            }
        }

        _pathfinder.Restore(obstacles, pending, navigationVersion);
    }

    private IEnumerable<NavigationFootprint> BlockingFootprints()
    {
        Node scope = GetMatchScope();
        Godot.Collections.Array<Node> sources = GetTree().GetNodesInGroup(ArenaBuilder.NavSourceGroup);
        for (int i = 0; i < sources.Count; i++)
        {
            if (sources[i] is NavigationFootprint footprint
                && GodotObject.IsInstanceValid(footprint)
                && footprint.IsInsideTree()
                && !footprint.IsQueuedForDeletion()
                && scope.IsAncestorOf(footprint))
            {
                yield return footprint;
            }
        }
    }

    /// <summary>The node holding this match's world: the arena the containers sit in, else the scene root.</summary>
    private Node GetMatchScope()
    {
        Node? container = _buildingsContainer ?? _depositsContainer ?? _robotsContainer;
        Node? arena = container != null && GodotObject.IsInstanceValid(container) ? container.GetParent() : null;
        return arena ?? GetTree().Root;
    }
}
