using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using NexusClash.Simulation.Matches;
using DotRecast.Core;
using DotRecast.Core.Numerics;
using DotRecast.Detour;
using DotRecast.Recast;
using DotRecast.Recast.Geom;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Profiling;

namespace NexusClash.Simulation.Navigation;

/// <summary>
/// <see cref="IPathfinder"/> on a tiled DotRecast navmesh built from a Map's
/// <see cref="WalkableGround"/>, with footprints as unwalkable convex volumes.
///
/// Determinism: a tile follows from the geometry and its place alone, whichever thread voxelises
/// it, convex volumes go in entity-id order, and after
/// any change the Detour navmesh is put together afresh from every tile's data in row-major order.
/// So the navmesh (down to its polygon references and link order, which A* ties depend on) is the
/// same whether it came from a series of changes or from one <see cref="Restore"/>. Only the tiles
/// a footprint change touches are voxelised again, a restore's included (it diffs the restored
/// footprints against those the tiles were built with); assembling the navmesh is cheap.
/// </summary>
public sealed partial class DotRecastPathfinder : IPathfinder
{
    /// <summary>Voxel edge in metres, as Godot's bake used.</summary>
    public const float VoxelSize = 0.25f;

    /// <summary>Voxel height in metres, as Godot's bake used.</summary>
    public const float VoxelHeight = 0.25f;

    /// <summary>The steepest ground the navmesh walks, in degrees.</summary>
    public const float MaxSlopeDegrees = 45f;

    /// <summary>Tile edge in voxels (16 m): a footprint change rebuilds the few tiles it overlaps.</summary>
    public const int TileVoxels = 64;

    private const int VertsPerPoly = 6;
    private const int MaxPathPolys = 4096;
    private const int MaxCorners = 1024;
    private const ushort WalkFlag = 1;

    /// <summary>Polygons a straight-walk raycast lists; Detour walks on past the end of the list.</summary>
    private const int RaycastPolys = 32;

    /// <summary>How short of its end a straight walk may stop and still count as getting there, in metres (corners sit on the navmesh's edge).</summary>
    private const float StraightWalkTolerance = 0.05f;

    /// <summary>How far beside a start on the navmesh's edge a straight walk is tried again, in metres.</summary>
    private const float EdgeNudge = 0.05f;

    /// <summary>How far below and above a footprint's ground point it cuts the navmesh, in metres.</summary>
    private const float FootprintDepth = 0.5f;
    private const float FootprintRise = MapTerrain.LevelHeight * 0.75f;

    /// <summary>How far to each side a nearest polygon is looked for first, in metres.</summary>
    private const float NearSearch = 0.5f;

    private static readonly Vector3 _defaultSearchExtents = new(4f, MapTerrain.LevelHeight * 2f, 4f);

    private readonly float[] _vertices;
    private readonly int[] _faces;
    private readonly RcSampleInputGeomProvider _geometry;
    private readonly RcConfig _config;
    private readonly RcVec3f _boundsMin;
    private readonly RcVec3f _boundsMax;
    private readonly int _tilesX;
    private readonly int _tilesZ;
    private readonly DtMeshData?[] _tiles;
    private readonly SortedDictionary<EntityId, NavFootprint> _footprints = new();

    /// <summary>The footprints the tiles were last built with: <see cref="_footprints"/> as of the last rebuild.</summary>
    private readonly SortedDictionary<EntityId, NavFootprint> _baked = new();
    private readonly SortedSet<EntityId> _pendingRemovals = new();
    private readonly SortedSet<int> _dirtyTiles = new();
    private readonly DtQueryDefaultFilter _filter = new();
    private readonly List<NavTile> _lastRebuiltTiles = new();

    // What FindPath works in, kept because it asks for tens of kilobytes on every query.
    private readonly long[] _pathPolys = new long[MaxPathPolys];
    private readonly DtStraightPath[] _pathCorners = new DtStraightPath[MaxCorners];
    private DtNavMeshQuery _query = null!;
    private PolygonSearch _search = null!;

    /// <summary>By what is closed. Made when first asked for, as most changes of the navmesh pass without a group move.</summary>
    private readonly Dictionary<ushort, NavIslands> _islands = [];
    private readonly Dictionary<ushort, DtQueryDefaultFilter> _filters = [];

    public DotRecastPathfinder(MapTerrain terrain)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        (float[] vertices, int[] faces) = Triangles(WalkableGround.Quads(terrain));
        if (faces.Length == 0)
        {
            throw new ArgumentException("The Map has no walkable ground.", nameof(terrain));
        }

        _vertices = vertices;
        _faces = faces;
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
        _bareTiles = [.. _tiles];
        _terrainWalls = CollectWalls(NavMesh);
    }

    private DotRecastPathfinder(DotRecastPathfinder source)
    {
        _vertices = source._vertices;
        _faces = source._faces;
        _geometry = new RcSampleInputGeomProvider(_vertices, _faces);
        _config = source._config;
        _boundsMin = source._boundsMin;
        _boundsMax = source._boundsMax;
        _tilesX = source._tilesX;
        _tilesZ = source._tilesZ;
        _tiles = new DtMeshData?[source._tiles.Length];
        for (int i = 0; i < source._tiles.Length; i++)
        {
            _tiles[i] = CloneTile(source._tiles[i]);
        }

        _bareTiles = source._bareTiles;
        _terrainWalls = source._terrainWalls;
        AssembleNavMesh();
    }

    private static DtMeshData? CloneTile(DtMeshData? tile)
    {
        if (tile == null)
        {
            return null;
        }

        var polys = new DtPoly[tile.polys.Length];
        for (int i = 0; i < tile.polys.Length; i++)
        {
            DtPoly source = tile.polys[i];
            DtPoly copy = new(source.index, source.verts.Length)
            {
                firstLink = DtDetour.DT_NULL_LINK,
                flags = source.flags,
                vertCount = source.vertCount,
                areaAndtype = source.areaAndtype,
            };
            Array.Copy(source.verts, copy.verts, source.verts.Length);
            Array.Copy(source.neis, copy.neis, source.neis.Length);
            polys[i] = copy;
        }

        return new DtMeshData
        {
            header = tile.header,
            polys = polys,
            verts = tile.verts,
            detailMeshes = tile.detailMeshes,
            detailVerts = tile.detailVerts,
            detailTris = tile.detailTris,
            bvTree = tile.bvTree,
            offMeshCons = tile.offMeshCons,
        };
    }

    /// <summary>
    /// Returns an independent copy of a freshly built pathfinder (no footprints carved yet),
    /// reusing its voxelised tiles and assembling a fresh Detour navmesh.
    /// </summary>
    public DotRecastPathfinder Clone()
    {
        if (_footprints.Count != 0 || _baked.Count != 0 || _pendingRemovals.Count != 0 || _opened.Length != 0 || _bakedOpened.Length != 0)
        {
            throw new InvalidOperationException("Only a clean pathfinder with no footprints can be cloned.");
        }

        return new DotRecastPathfinder(this);
    }

    public int NavigationVersion { get; private set; }

    public IReadOnlyDictionary<EntityId, NavFootprint> Footprints => _footprints;

    public IReadOnlyCollection<EntityId> PendingRemovals => _pendingRemovals;

    /// <summary>How many tiles the navmesh's grid has.</summary>
    public int TileCount => _tiles.Length;

    /// <summary>The tiles the last <see cref="ApplyChanges"/> or <see cref="Restore"/> voxelised again, row-major.</summary>
    public IReadOnlyList<NavTile> LastRebuiltTiles => _lastRebuiltTiles;

    /// <summary>The navmesh as it stands, for tests to ask Detour itself.</summary>
    internal DtNavMesh NavMesh => _query.GetAttachedNavMesh();

    /// <summary>Optional profiler hook (null by default) for navmesh rebuilds and path queries.</summary>
    public ISimulationProfiler? Profiler { get; set; }

    public NavPath FindPath(Vector3 from, Vector3 to, ushort closed = 0)
    {
        ISimulationProfiler? profiler = Profiler;
        profiler?.BeginSection(SimulationProfileSection.NavPathQuery);
        try
        {
            if (!TryFindNearestPoly(from, _defaultSearchExtents, closed, out long startRef, out RcVec3f start)
                || !TryFindNearestPoly(to, _defaultSearchExtents, closed, out long endRef, out RcVec3f end))
            {
                return NavPath.None;
            }

            long[] polys = _pathPolys;
            int polyCount = _search.FindPath(startRef, endRef, start, end, polys, closed);
            bool complete = polys[polyCount - 1] == endRef;
            if (!complete)
            {
                // Head for the reachable point nearest the end instead.
                _query.ClosestPointOnPoly(polys[polyCount - 1], end, out end, out _);
            }

            DtStraightPath[] straight = _pathCorners;
            DtStatus status = _query.FindStraightPath(start, end, polys, polyCount, straight, out int cornerCount, MaxCorners, 0);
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

    public int IslandAt(Vector3 point, ushort closed = 0)
    {
        ISimulationProfiler? profiler = Profiler;
        profiler?.BeginSection(SimulationProfileSection.NavPathQuery);
        try
        {
            if (!TryFindNearestPoly(point, _defaultSearchExtents, closed, out long polyRef, out _))
            {
                return 0;
            }

            if (!_islands.TryGetValue(closed, out NavIslands? islands))
            {
                islands = new NavIslands(NavMesh, closed);
                _islands.Add(closed, islands);
            }

            return islands.IslandOf(polyRef);
        }
        finally
        {
            profiler?.EndSection(SimulationProfileSection.NavPathQuery);
        }
    }

    public bool IsStraightWalkable(Vector3 from, Vector3 to, ushort closed = 0)
    {
        ISimulationProfiler? profiler = Profiler;
        profiler?.BeginSection(SimulationProfileSection.NavPathQuery);
        try
        {
            if (!TryFindNearestPoly(from, _defaultSearchExtents, closed, out long startRef, out RcVec3f start))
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

            if (GetsStraightThere(startRef, start, end, closed))
            {
                return true;
            }

            // A walk that runs along an edge, or starts on one (a Unit clamped onto a wall, or on a
            // corner), can stop on it without anything standing across the way. Try again from just beside
            // the start, either side of the walk: a walk that only grazes an edge gets there from one of
            // them. The hit's normal can't tell a graze from a wall, as Detour gives another edge's at times.
            Vector2 side = new(-way.Y / length * EdgeNudge, way.X / length * EdgeNudge);
            foreach (Vector2 nudge in (ReadOnlySpan<Vector2>)[side, -side])
            {
                Vector3 beside = new(start.X + nudge.X, start.Y, start.Z + nudge.Y);
                if (TryFindNearestPoly(beside, _defaultSearchExtents, closed, out long besideRef, out RcVec3f besideStart)
                    && GetsStraightThere(besideRef, besideStart, end, closed))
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

    /// <summary>True when a ray from <paramref name="start"/> to <paramref name="end"/> meets no edge of the navmesh more than a few centimetres short of the end.</summary>
    private bool GetsStraightThere(long startRef, RcVec3f start, RcVec3f end, ushort closed)
    {
        float length = SimMath.Length(new Vector2(end.X - start.X, end.Z - start.Z));
        if (length <= StraightWalkTolerance)
        {
            return true;
        }

        // Detour keeps walking the ray when the polygon buffer fills, so a short buffer only costs the
        // list of polygons crossed, which this check doesn't need.
        Span<long> crossed = stackalloc long[RaycastPolys];
        DtStatus status = _query.Raycast(startRef, start, end, FilterFor(closed), out float t, out _, crossed, out _, RaycastPolys);

        // t is float.MaxValue when the ray ends inside the navmesh; otherwise the share of the way it got.
        return !status.Failed() && (t == float.MaxValue || t * length >= length - StraightWalkTolerance);
    }

    public bool TryFindNearestPoint(Vector3 point, out Vector3 nearest, Vector3? halfExtents = null, ushort closed = 0)
    {
        ISimulationProfiler? profiler = Profiler;
        profiler?.BeginSection(SimulationProfileSection.NavPathQuery);
        try
        {
            bool found = TryFindNearestPoly(point, halfExtents ?? _defaultSearchExtents, closed, out _, out RcVec3f snapped);
            nearest = found ? ToNumerics(snapped) : point;
            return found;
        }
        finally
        {
            profiler?.EndSection(SimulationProfileSection.NavPathQuery);
        }
    }

    private void RebuildAllTiles()
    {
        SyncConvexVolumes();
        _lastRebuiltTiles.Clear();
        BuildTiles([.. Enumerable.Range(0, _tiles.Length)]);
        AssembleNavMesh();
    }

    /// <summary>Puts every footprint into the geometry as an unwalkable volume, in entity-id order.</summary>
    private void SyncConvexVolumes()
    {
        _geometry.ClearConvexVolumes();
        foreach (NavFootprint footprint in _footprints.Values)
        {
            foreach (NavFootprint solid in footprint.Parts())
            {
                AddVolume(solid, RcRecast.RC_NULL_AREA);
            }

            if (footprint is { PassWidth: > 0f, Keeper: > 0 })
            {
                // Ground of its own kind, so that it gets polygons of its own.
                AddVolume(footprint.Pass(), footprint.Keeper);
            }
        }
    }

    /// <summary>What Detour may walk for whoever <paramref name="closed"/> keeps out.</summary>
    private DtQueryDefaultFilter FilterFor(ushort closed)
    {
        if (closed == 0)
        {
            return _filter;
        }

        if (!_filters.TryGetValue(closed, out DtQueryDefaultFilter? filter))
        {
            filter = new DtQueryDefaultFilter();
            filter.SetExcludeFlags(closed);
            _filters.Add(closed, filter);
        }

        return filter;
    }

    /// <summary>
    /// Builds the tiles numbered <paramref name="indices"/>, side by side on several threads. A tile follows from the geometry, which nobody changes
    /// meanwhile, and its own place, so it is the same whichever thread builds it and whenever.
    /// That holds because DotRecast 2026.3.1 keeps no pool or scratch buffer between tiles and only reads the geometry it is given: check it again when
    /// upgrading DotRecast, as a tile that came out different would put a match out of sync.
    /// </summary>
    private void BuildTiles(int[] indices)
    {
        foreach (int index in indices)
        {
            _lastRebuiltTiles.Add(new NavTile(index % _tilesX, index / _tilesX));
        }

        // The context holds Recast's timers. Left to itself Recast makes new ones for every tile, which takes a quarter of the time a tile does.
        Parallel.ForEach(indices, () => new RcContext(), (index, _, context) =>
        {
            _tiles[index] = BuildTile(context, index % _tilesX, index / _tilesX);
            return context;
        }, _ => { });
    }

    private DtMeshData? BuildTile(RcContext context, int tileX, int tileZ)
    {
        RcHeightfield solid = RcVoxelizations.BuildSolidHeightfield(context, _geometry, new RcBuilderConfig(_config, _boundsMin, _boundsMax, tileX, tileZ));
        AddOpened(context, solid);
        RcBuilderResult result = new RcBuilder().Build(context, tileX, tileZ, _geometry, _config, solid, keepInterResults: false);
        return CreateTileData(result, tileX, tileZ);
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
            // Detour's default filter only walks polygons with a flag set. A shut way has that of whoever keeps it.
            mesh.flags[i] = mesh.areas[i] == RcRecast.RC_WALKABLE_AREA ? WalkFlag : 1 << mesh.areas[i];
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
        DtNavMesh navMesh = Assemble(_tiles);
        _query = new DtNavMeshQuery(navMesh);
        _search = new PolygonSearch(navMesh);
        _islands.Clear();
    }

    private DtNavMesh Assemble(IEnumerable<DtMeshData?> tiles)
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
        foreach (DtMeshData? tile in tiles)
        {
            if (tile != null)
            {
                navMesh.AddTile(tile, 0, 0, out _);
            }
        }

        return navMesh;
    }

    /// <summary>
    /// The polygon nearest <paramref name="point"/> within <paramref name="halfExtents"/>. Nearly every point asked about lies on the navmesh
    /// or next to it, so a narrow box, as high as the asked one, is searched first: it holds few polygons, and every one that is nearer than
    /// what it finds. Its answer stands when that is over the polygon or nearer than the box is wide; then it is also what the whole box gives.
    /// </summary>
    private bool TryFindNearestPoly(Vector3 point, Vector3 halfExtents, ushort closed, out long polyRef, out RcVec3f nearest)
    {
        if (halfExtents.X > NearSearch && halfExtents.Z > NearSearch)
        {
            Vector3 narrow = new(NearSearch, halfExtents.Y, NearSearch);
            DtStatus near = _query.FindNearestPoly(ToRecast(point), ToRecast(narrow), FilterFor(closed), out polyRef, out nearest, out bool isOver);
            if (near.Succeeded() && polyRef != 0)
            {
                Vector3 away = ToNumerics(nearest) - point;
                if ((isOver && SimMath.Abs(away.Y) <= MapTerrain.AgentMaxClimb) || SimMath.LengthSquared(away) < NearSearch * NearSearch)
                {
                    return true;
                }
            }
        }

        DtStatus status = _query.FindNearestPoly(ToRecast(point), ToRecast(halfExtents), FilterFor(closed), out polyRef, out nearest, out _);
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
