using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Matches;
using DotRecast.Core.Numerics;
using DotRecast.Detour;
using DotRecast.Recast;
using DotRecast.Recast.Geom;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Profiling;

namespace NexusClash.Simulation.Navigation;

/// <summary>
/// <see cref="IPathfinder"/> on a tiled DotRecast navmesh built from a Map's
/// <see cref="WalkableGround"/>, with obstacles as unwalkable convex volumes.
///
/// Determinism: tiles are voxelised one at a time, convex volumes go in entity-id order, and after
/// any change the Detour navmesh is put together afresh from every tile's data in row-major order.
/// So the navmesh (down to its polygon references and link order, which A* ties depend on) is the
/// same whether it came from a series of changes or from one <see cref="Restore"/>. Only the tiles
/// an obstacle change touches are voxelised again; assembling the navmesh is cheap.
/// </summary>
public sealed class DotRecastPathfinder : IPathfinder
{
    /// <summary>Voxel edge in metres, as Godot's bake used.</summary>
    public const float VoxelSize = 0.25f;

    /// <summary>Voxel height in metres, as Godot's bake used.</summary>
    public const float VoxelHeight = 0.25f;

    /// <summary>The steepest ground the navmesh walks, in degrees.</summary>
    public const float MaxSlopeDegrees = 45f;

    /// <summary>Tile edge in voxels (16 m): an obstacle change rebuilds the few tiles it overlaps.</summary>
    public const int TileVoxels = 64;

    private const int VertsPerPoly = 6;
    private const int MaxPathPolys = 4096;
    private const int MaxCorners = 1024;
    private const ushort WalkFlag = 1;

    /// <summary>Polygons a straight-walk raycast lists; Detour walks on past the end of the list.</summary>
    private const int RaycastPolys = 32;

    /// <summary>How short of its end a straight walk may stop and still count as getting there, in metres (corners sit on the navmesh's edge).</summary>
    private const float StraightWalkTolerance = 0.05f;

    /// <summary>An edge a straight walk meets more head-on than this blocks it (cos 45°); a flatter hit grazes an edge the walk runs along.</summary>
    private const float BlockingHitCosine = 0.7071f;

    /// <summary>How far beside a start on the navmesh's edge a straight walk is tried again, in metres.</summary>
    private const float EdgeNudge = 0.05f;

    /// <summary>How far below and above an obstacle's ground point it cuts the navmesh, in metres.</summary>
    private const float ObstacleDepth = 0.5f;
    private const float ObstacleRise = MapTerrain.LevelHeight * 0.75f;

    private static readonly Vector3 _defaultSearchExtents = new(4f, MapTerrain.LevelHeight * 2f, 4f);

    private readonly RcSampleInputGeomProvider _geometry;
    private readonly RcConfig _config;
    private readonly RcVec3f _boundsMin;
    private readonly RcVec3f _boundsMax;
    private readonly int _tilesX;
    private readonly int _tilesZ;
    private readonly DtMeshData?[] _tiles;
    private readonly SortedDictionary<EntityId, NavObstacle> _obstacles = new();
    private readonly SortedSet<EntityId> _pendingRemovals = new();
    private readonly SortedSet<int> _dirtyTiles = new();
    private readonly DtQueryDefaultFilter _filter = new();
    private readonly List<NavTile> _lastRebuiltTiles = new();
    private DtNavMeshQuery _query = null!;

    public DotRecastPathfinder(MapTerrain terrain)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        (float[] vertices, int[] faces) = Triangles(WalkableGround.Quads(terrain));
        if (faces.Length == 0)
        {
            throw new ArgumentException("The Map has no walkable ground.", nameof(terrain));
        }

        _geometry = new RcSampleInputGeomProvider(vertices, faces);
        // The tile grid covers the whole Map grid, so tiles line up with cells whatever the outline.
        Vector2 origin = terrain.Origin;
        Vector2 size = terrain.Size;
        _boundsMin = new RcVec3f(origin.X, _geometry.GetMeshBoundsMin().Y, origin.Y);
        _boundsMax = new RcVec3f(origin.X + size.X, _geometry.GetMeshBoundsMax().Y, origin.Y + size.Y);
        _config = new RcConfig(
            useTiles: true,
            TileVoxels,
            TileVoxels,
            RcConfig.CalcBorder(MapTerrain.AgentRadius, VoxelSize),
            RcPartition.WATERSHED,
            VoxelSize,
            VoxelHeight,
            MaxSlopeDegrees,
            MapTerrain.AgentHeight,
            MapTerrain.AgentRadius,
            MapTerrain.AgentMaxClimb,
            // Godot's bake defaults: regions of at least 2x2 voxels, merged below 20x20.
            minRegionArea: 2 * 2 * VoxelSize * VoxelSize,
            mergeRegionArea: 20 * 20 * VoxelSize * VoxelSize,
            edgeMaxLen: 0f,
            edgeMaxError: 1.3f,
            VertsPerPoly,
            detailSampleDist: 6f,
            detailSampleMaxError: 1f,
            filterLowHangingObstacles: false,
            filterLedgeSpans: false,
            filterWalkableLowHeightSpans: false,
            new RcAreaModification(RcRecast.RC_WALKABLE_AREA),
            buildMeshDetail: true);
        RcRecast.CalcGridSize(_boundsMin, _boundsMax, VoxelSize, out int voxelsX, out int voxelsZ);
        _tilesX = (voxelsX + TileVoxels - 1) / TileVoxels;
        _tilesZ = (voxelsZ + TileVoxels - 1) / TileVoxels;
        _tiles = new DtMeshData?[_tilesX * _tilesZ];
        RebuildAllTiles();
    }

    public int NavigationVersion { get; private set; }

    public IReadOnlyDictionary<EntityId, NavObstacle> Obstacles => _obstacles;

    public IReadOnlyCollection<EntityId> PendingRemovals => _pendingRemovals;

    /// <summary>How many tiles the navmesh's grid has.</summary>
    public int TileCount => _tiles.Length;

    /// <summary>The tiles the last <see cref="ApplyChanges"/> or <see cref="Restore"/> voxelised again, row-major.</summary>
    public IReadOnlyList<NavTile> LastRebuiltTiles => _lastRebuiltTiles;

    /// <summary>Optional profiler hook (null by default) for navmesh rebuilds and path queries.</summary>
    public ISimulationProfiler? Profiler { get; set; }

    public NavPath FindPath(Vector3 from, Vector3 to)
    {
        ISimulationProfiler? profiler = Profiler;
        profiler?.BeginSection(SimulationProfileSection.NavPathQuery);
        try
        {
            if (!TryFindNearestPoly(from, _defaultSearchExtents, out long startRef, out RcVec3f start)
                || !TryFindNearestPoly(to, _defaultSearchExtents, out long endRef, out RcVec3f end))
            {
                return NavPath.None;
            }

            long[] polys = new long[MaxPathPolys];
            DtStatus status = _query.FindPath(startRef, endRef, start, end, _filter, polys, out int polyCount, MaxPathPolys);
            if (status.Failed() || polyCount == 0)
            {
                return NavPath.None;
            }

            bool complete = polys[polyCount - 1] == endRef;
            if (!complete)
            {
                // Head for the reachable point nearest the end instead.
                _query.ClosestPointOnPoly(polys[polyCount - 1], end, out end, out _);
            }

            var straight = new DtStraightPath[MaxCorners];
            status = _query.FindStraightPath(start, end, polys, polyCount, straight, out int cornerCount, MaxCorners, 0);
            if (status.Failed() || cornerCount == 0)
            {
                return NavPath.None;
            }

            var corners = new Vector3[cornerCount];
            for (int i = 0; i < cornerCount; i++)
            {
                corners[i] = ToNumerics(straight[i].pos);
            }

            return new NavPath(corners, complete);
        }
        finally
        {
            profiler?.EndSection(SimulationProfileSection.NavPathQuery);
        }
    }

    public bool IsStraightWalkable(Vector3 from, Vector3 to)
    {
        ISimulationProfiler? profiler = Profiler;
        profiler?.BeginSection(SimulationProfileSection.NavPathQuery);
        try
        {
            if (!TryFindNearestPoly(from, _defaultSearchExtents, out long startRef, out RcVec3f start))
            {
                return false;
            }

            RcVec3f end = ToRecast(to);
            Vector2 way = new(end.X - start.X, end.Z - start.Z);
            float length = SimMath.Length(way);
            if (length <= StraightWalkTolerance)
            {
                return true;
            }

            if (!IsBlockedHeadOn(startRef, start, end, length, out bool hitAtStart))
            {
                return true;
            }

            if (!hitAtStart)
            {
                return false;
            }

            // The ray starts on the navmesh's edge (a Robot clamped onto a wall, or on a corner), where a hit
            // at the very start says little about which edge faces it. Try again from just beside the start,
            // either side of the ray: the way is clear when either gets there.
            Vector2 side = new(-way.Y / length * EdgeNudge, way.X / length * EdgeNudge);
            foreach (Vector2 nudge in (ReadOnlySpan<Vector2>)[side, -side])
            {
                Vector3 beside = new(start.X + nudge.X, start.Y, start.Z + nudge.Y);
                if (TryFindNearestPoly(beside, _defaultSearchExtents, out long besideRef, out RcVec3f besideStart)
                    && !IsBlockedHeadOn(besideRef, besideStart, end, SimMath.Length(new Vector2(end.X - besideStart.X, end.Z - besideStart.Z)), out _))
                {
                    return true;
                }
            }

            return false;
        }
        finally
        {
            profiler?.EndSection(SimulationProfileSection.NavPathQuery);
        }
    }

    /// <summary>
    /// True when a ray from <paramref name="start"/> meets the navmesh's edge short of <paramref name="end"/>
    /// at an edge facing into it. A ray running along an edge only grazes it: Detour reports a hit
    /// whose normal is square to the ray, and that doesn't block. <paramref name="hitAtStart"/> says
    /// the blocking hit was within a few centimetres of the start.
    /// </summary>
    private bool IsBlockedHeadOn(long startRef, RcVec3f start, RcVec3f end, float length, out bool hitAtStart)
    {
        hitAtStart = false;
        if (length <= StraightWalkTolerance)
        {
            return false;
        }

        // Detour keeps walking the ray when the polygon buffer fills, so a short buffer only costs the
        // list of polygons crossed, which this check doesn't need.
        Span<long> crossed = stackalloc long[RaycastPolys];
        DtStatus status = _query.Raycast(startRef, start, end, _filter, out float t, out RcVec3f hitNormal, crossed, out _, RaycastPolys);
        if (status.Failed())
        {
            return true;
        }

        // t is float.MaxValue when the ray ends inside the navmesh; otherwise the share of the way it got.
        if (t == float.MaxValue || t * length >= length - StraightWalkTolerance)
        {
            return false;
        }

        float into = -((hitNormal.X * (end.X - start.X)) + (hitNormal.Z * (end.Z - start.Z))) / length;
        if (SimMath.Abs(into) < BlockingHitCosine)
        {
            return false;
        }

        hitAtStart = t * length <= StraightWalkTolerance;
        return true;
    }

    public bool TryFindNearestPoint(Vector3 point, out Vector3 nearest, Vector3? halfExtents = null)
    {
        ISimulationProfiler? profiler = Profiler;
        profiler?.BeginSection(SimulationProfileSection.NavPathQuery);
        try
        {
            bool found = TryFindNearestPoly(point, halfExtents ?? _defaultSearchExtents, out _, out RcVec3f snapped);
            nearest = found ? ToNumerics(snapped) : point;
            return found;
        }
        finally
        {
            profiler?.EndSection(SimulationProfileSection.NavPathQuery);
        }
    }

    public void SetObstacle(EntityId entityId, NavObstacle obstacle)
    {
        if (_obstacles.TryGetValue(entityId, out NavObstacle old))
        {
            if (old == obstacle)
            {
                return;
            }

            MarkDirty(old);
        }

        _obstacles[entityId] = obstacle;
        _pendingRemovals.Remove(entityId);
        MarkDirty(obstacle);
    }

    public bool RemoveObstacle(EntityId entityId)
    {
        if (!_obstacles.Remove(entityId, out NavObstacle old))
        {
            return false;
        }

        _pendingRemovals.Add(entityId);
        MarkDirty(old);
        return true;
    }

    public void ApplyChanges()
    {
        if (_dirtyTiles.Count == 0)
        {
            _pendingRemovals.Clear();
            return;
        }

        ISimulationProfiler? profiler = Profiler;
        profiler?.BeginSection(SimulationProfileSection.NavmeshRebuild);
        try
        {
            SyncConvexVolumes();
            _lastRebuiltTiles.Clear();
            foreach (int index in _dirtyTiles)
            {
                BuildTile(index % _tilesX, index / _tilesX);
            }

            _dirtyTiles.Clear();
            _pendingRemovals.Clear();
            AssembleNavMesh();
            NavigationVersion++;
        }
        finally
        {
            profiler?.EndSection(SimulationProfileSection.NavmeshRebuild);
        }
    }

    public void Restore(
        IEnumerable<KeyValuePair<EntityId, NavObstacle>> obstacles,
        IEnumerable<KeyValuePair<EntityId, NavObstacle>> pendingRemovals,
        int navigationVersion)
    {
        ArgumentNullException.ThrowIfNull(obstacles);
        ArgumentNullException.ThrowIfNull(pendingRemovals);
        _obstacles.Clear();
        _pendingRemovals.Clear();
        foreach (KeyValuePair<EntityId, NavObstacle> entry in obstacles)
        {
            _obstacles.Add(entry.Key, entry.Value);
        }

        List<EntityId> removing = new();
        foreach (KeyValuePair<EntityId, NavObstacle> entry in pendingRemovals)
        {
            _obstacles[entry.Key] = entry.Value;
            removing.Add(entry.Key);
        }

        _dirtyTiles.Clear();
        ISimulationProfiler? profiler = Profiler;
        profiler?.BeginSection(SimulationProfileSection.NavmeshRebuild);
        try
        {
            RebuildAllTiles();
        }
        finally
        {
            profiler?.EndSection(SimulationProfileSection.NavmeshRebuild);
        }

        NavigationVersion = navigationVersion;
        foreach (EntityId id in removing)
        {
            RemoveObstacle(id);
        }
    }

    private void RebuildAllTiles()
    {
        SyncConvexVolumes();
        _lastRebuiltTiles.Clear();
        for (int z = 0; z < _tilesZ; z++)
        {
            for (int x = 0; x < _tilesX; x++)
            {
                BuildTile(x, z);
            }
        }

        AssembleNavMesh();
    }

    /// <summary>Puts every obstacle into the geometry as an unwalkable volume, in entity-id order.</summary>
    private void SyncConvexVolumes()
    {
        _geometry.ClearConvexVolumes();
        foreach (NavObstacle obstacle in _obstacles.Values)
        {
            Vector2[] corners = obstacle.Corners();
            float[] verts = new float[corners.Length * 3];
            for (int i = 0; i < corners.Length; i++)
            {
                verts[i * 3] = corners[i].X;
                verts[i * 3 + 1] = obstacle.Center.Y;
                verts[i * 3 + 2] = corners[i].Y;
            }

            _geometry.AddConvexVolume(
                verts,
                obstacle.Center.Y - ObstacleDepth,
                obstacle.Center.Y + ObstacleRise,
                new RcAreaModification(RcRecast.RC_NULL_AREA));
        }
    }

    private void BuildTile(int tileX, int tileZ)
    {
        _lastRebuiltTiles.Add(new NavTile(tileX, tileZ));
        RcBuilderResult result = new RcBuilder().Build(_geometry, new RcBuilderConfig(_config, _boundsMin, _boundsMax, tileX, tileZ), false);
        _tiles[tileZ * _tilesX + tileX] = CreateTileData(result, tileX, tileZ);
    }

    private DtMeshData? CreateTileData(RcBuilderResult result, int tileX, int tileZ)
    {
        RcPolyMesh mesh = result.Mesh;
        if (mesh.npolys == 0)
        {
            return null;
        }

        for (int i = 0; i < mesh.npolys; i++)
        {
            // Detour's default filter only walks polygons with a flag set.
            mesh.flags[i] = WalkFlag;
        }

        RcPolyMeshDetail detail = result.MeshDetail;
        DtNavMeshCreateParams create = new()
        {
            verts = mesh.verts,
            vertCount = mesh.nverts,
            polys = mesh.polys,
            polyAreas = mesh.areas,
            polyFlags = mesh.flags,
            polyCount = mesh.npolys,
            nvp = mesh.nvp,
            detailMeshes = detail.meshes,
            detailVerts = detail.verts,
            detailVertsCount = detail.nverts,
            detailTris = detail.tris,
            detailTriCount = detail.ntris,
            walkableHeight = MapTerrain.AgentHeight,
            walkableRadius = MapTerrain.AgentRadius,
            walkableClimb = MapTerrain.AgentMaxClimb,
            bmin = mesh.bmin,
            bmax = mesh.bmax,
            cs = VoxelSize,
            ch = VoxelHeight,
            buildBvTree = true,
            tileX = tileX,
            tileZ = tileZ,
            offMeshConVerts = Array.Empty<float>(),
            offMeshConRad = Array.Empty<float>(),
            offMeshConDir = Array.Empty<int>(),
            offMeshConAreas = Array.Empty<int>(),
            offMeshConFlags = Array.Empty<int>(),
            offMeshConUserID = Array.Empty<int>()
        };
        return DtNavMeshBuilder.CreateNavMeshData(create);
    }

    /// <summary>A fresh Detour navmesh from every tile, added in row-major order.</summary>
    private void AssembleNavMesh()
    {
        int tileBits = SimMath.Min(DtUtils.Ilog2(DtUtils.NextPow2(_tiles.Length)), 14);
        DtNavMeshParams parameters = new()
        {
            orig = _boundsMin,
            tileWidth = TileVoxels * VoxelSize,
            tileHeight = TileVoxels * VoxelSize,
            maxTiles = 1 << tileBits,
            maxPolys = 1 << (22 - tileBits)
        };
        DtNavMesh navMesh = new();
        navMesh.Init(parameters, VertsPerPoly);
        foreach (DtMeshData? tile in _tiles)
        {
            if (tile != null)
            {
                navMesh.AddTile(tile, 0, 0, out _);
            }
        }

        _query = new DtNavMeshQuery(navMesh);
    }

    /// <summary>Marks every tile whose voxelised area (the tile plus its border) the obstacle's volume reaches.</summary>
    private void MarkDirty(NavObstacle obstacle)
    {
        Vector2[] corners = obstacle.Corners();
        Vector2 min = corners[0];
        Vector2 max = corners[0];
        foreach (Vector2 corner in corners)
        {
            min = Vector2.Min(min, corner);
            max = Vector2.Max(max, corner);
        }

        // One voxel of slack on top of the border covers rounding where the volume meets a voxel edge.
        float reach = (_config.BorderSize + 1) * VoxelSize;
        float tileEdge = TileVoxels * VoxelSize;
        int minX = SimMath.Max(0, (int)SimMath.Floor((min.X - reach - _boundsMin.X) / tileEdge));
        int maxX = SimMath.Min(_tilesX - 1, (int)SimMath.Floor((max.X + reach - _boundsMin.X) / tileEdge));
        int minZ = SimMath.Max(0, (int)SimMath.Floor((min.Y - reach - _boundsMin.Z) / tileEdge));
        int maxZ = SimMath.Min(_tilesZ - 1, (int)SimMath.Floor((max.Y + reach - _boundsMin.Z) / tileEdge));
        for (int z = minZ; z <= maxZ; z++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                _dirtyTiles.Add(z * _tilesX + x);
            }
        }
    }

    private bool TryFindNearestPoly(Vector3 point, Vector3 halfExtents, out long polyRef, out RcVec3f nearest)
    {
        DtStatus status = _query.FindNearestPoly(ToRecast(point), ToRecast(halfExtents), _filter, out polyRef, out nearest, out _);
        return status.Succeeded() && polyRef != 0;
    }

    /// <summary>
    /// Vertices and triangle indices for Recast. Each quad's triangles are wound so their normal
    /// points up by Recast's rule (edge AB x edge AC).
    /// </summary>
    private static (float[] Vertices, int[] Faces) Triangles(IReadOnlyList<GroundQuad> quads)
    {
        float[] vertices = new float[quads.Count * 4 * 3];
        int[] faces = new int[quads.Count * 6];
        for (int q = 0; q < quads.Count; q++)
        {
            GroundQuad quad = quads[q];
            int v = q * 4;
            Put(vertices, v, quad.A);
            Put(vertices, v + 1, quad.B);
            Put(vertices, v + 2, quad.C);
            Put(vertices, v + 3, quad.D);
            int f = q * 6;
            faces[f] = v;
            faces[f + 1] = v + 2;
            faces[f + 2] = v + 1;
            faces[f + 3] = v;
            faces[f + 4] = v + 3;
            faces[f + 5] = v + 2;
        }

        return (vertices, faces);
    }

    private static void Put(float[] vertices, int vertex, Vector3 position)
    {
        vertices[vertex * 3] = position.X;
        vertices[vertex * 3 + 1] = position.Y;
        vertices[vertex * 3 + 2] = position.Z;
    }

    private static RcVec3f ToRecast(Vector3 value) => new(value.X, value.Y, value.Z);

    private static Vector3 ToNumerics(RcVec3f value) => new(value.X, value.Y, value.Z);
}
