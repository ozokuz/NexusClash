using System;
using System.Numerics;
using DotRecast.Core.Numerics;
using DotRecast.Detour;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Profiling;

namespace NexusClash.Simulation.Navigation;

/// <summary>What the parts of the navmesh that hang together tell without a search.</summary>
public sealed partial class DotRecastPathfinder
{
    /// <summary>Added to the distance asked for, so that rounding never hides ground that a path could end on.</summary>
    private const float IslandMargin = 0.05f;

    public int IslandAt(Vector3 point, ushort closed = 0)
    {
        closed = WithTimed(closed);
        ISimulationProfiler? profiler = Profiler;
        profiler?.BeginSection(SimulationProfileSection.NavPathQuery);
        try
        {
            return TryFindNearestPoly(point, _defaultSearchExtents, closed, out long polyRef, out _) ? IslandsFor(closed).IslandOf(polyRef) : 0;
        }
        finally
        {
            profiler?.EndSection(SimulationProfileSection.NavPathQuery);
        }
    }

    public bool MayEndNear(int island, Vector3 point, float distance, ushort closed = 0)
    {
        closed = WithTimed(closed);
        ISimulationProfiler? profiler = Profiler;
        profiler?.BeginSection(SimulationProfileSection.NavPathQuery);
        try
        {
            float reach = distance + IslandMargin;
            IslandNear near = new(_query, IslandsFor(closed), island, ToRecast(point), reach);
            // As high as the Map, for a path may end above or below the point.
            RcVec3f box = new(reach, _boundsMax.Y - _boundsMin.Y + MapTerrain.LevelHeight, reach);
            DtStatus status = _query.QueryPolygons(ToRecast(point), box, FilterFor(closed), ref near);
            return status.Failed() || near.IsFound;
        }
        finally
        {
            profiler?.EndSection(SimulationProfileSection.NavPathQuery);
        }
    }

    private NavIslands IslandsFor(ushort closed)
    {
        if (!_islands.TryGetValue(closed, out NavIslands? islands))
        {
            islands = new NavIslands(NavMesh, closed);
            _islands.Add(closed, islands);
        }

        return islands;
    }

    /// <summary>Looks through the polygons round a point for one of an island that comes near enough across the ground.</summary>
    private struct IslandNear(DtNavMeshQuery query, NavIslands islands, int island, RcVec3f point, float reach) : IDtPolyQuery
    {
        public bool IsFound { get; private set; }

        public void Process(DtMeshTile tile, ReadOnlySpan<int> polys, ReadOnlySpan<long> refs, int count)
        {
            for (int i = 0; i < count && !IsFound; i++)
            {
                int found = islands.IslandOf(refs[i]);
                if (found != 0 && found != island)
                {
                    continue;
                }

                query.ClosestPointOnPoly(refs[i], point, out RcVec3f closest, out _);
                IsFound = SimMath.LengthSquared(new Vector2(closest.X - point.X, closest.Z - point.Z)) <= reach * reach;
            }
        }
    }
}
