using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.World;

/// <summary>
/// The ground of a generated Map: stepped tops at each cell's Elevation level, sloped Ramps,
/// Cliff walls wherever ground drops to a lower neighbour, and sides falling away at the Map
/// edge. Only the walkable tops and the Ramps are the navmesh source, so the outline replaces
/// the old border walls and Robots change level only over Ramps.
/// </summary>
public sealed partial class MapGround : StaticBody3D
{
    /// <summary>How far the slab's sides drop below level 0 at the Map edge.</summary>
    public const float EdgeDrop = 1f;

    private const float WallEpsilon = 0.001f;

    private Vector3[] _walkableFaces = [];

    /// <summary>Triangles (three vertices each, in local space) of walkable ground for navmesh baking.</summary>
    public Vector3[] WalkableFaces => _walkableFaces;

    public static MapGround Create(MapTerrain terrain, Material material)
    {
        MapGround ground = new() { Name = "Ground" };
        List<Vector3> faces = new();
        SurfaceTool surface = new();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        AddLevelTops(terrain, faces, surface);
        foreach (MapRamp ramp in terrain.Ramps)
        {
            AddRampTop(terrain, ramp, faces, surface);
        }

        ground._walkableFaces = faces.ToArray();
        List<Vector3> solid = new(faces);
        AddWalls(terrain, solid, surface);

        ArrayMesh mesh = surface.Commit();
        ground.AddChild(new MeshInstance3D { Name = "GroundMesh", Mesh = mesh, MaterialOverride = material });
        ground.AddChild(new CollisionShape3D
        {
            Name = "CollisionShape3D",
            Shape = new ConcavePolygonShape3D { Data = solid.ToArray(), BackfaceCollision = true }
        });
        return ground;
    }

    /// <summary>Flat tops: runs of walkable, non-Ramp cells of one level along each row.</summary>
    private static void AddLevelTops(MapTerrain terrain, List<Vector3> faces, SurfaceTool surface)
    {
        Vector2 origin = terrain.Origin.ToGodot();
        float cell = MapTerrain.CellSize;
        for (int z = 0; z < terrain.CellsZ; z++)
        {
            int x = 0;
            while (x < terrain.CellsX)
            {
                if (!IsFlatTop(terrain, x, z))
                {
                    x++;
                    continue;
                }

                int start = x;
                int level = terrain.LevelAt(terrain.Index(x, z));
                while (x < terrain.CellsX && IsFlatTop(terrain, x, z) && terrain.LevelAt(terrain.Index(x, z)) == level)
                {
                    x++;
                }

                float y = level * MapTerrain.LevelHeight;
                float x0 = origin.X + start * cell;
                float x1 = origin.X + x * cell;
                float z0 = origin.Y + z * cell;
                float z1 = z0 + cell;
                AddQuad(faces, surface,
                    new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1));
            }
        }
    }

    private static bool IsFlatTop(MapTerrain terrain, int x, int z)
    {
        int index = terrain.Index(x, z);
        return terrain.IsWalkable(index) && !terrain.IsRamp(index);
    }

    private static void AddRampTop(MapTerrain terrain, MapRamp ramp, List<Vector3> faces, SurfaceTool surface)
    {
        Vector2 origin = terrain.Origin.ToGodot();
        float cell = MapTerrain.CellSize;
        float x0 = origin.X + ramp.MinX * cell;
        float x1 = origin.X + (ramp.MinX + ramp.SizeX) * cell;
        float z0 = origin.Y + ramp.MinZ * cell;
        float z1 = origin.Y + (ramp.MinZ + ramp.SizeZ) * cell;
        Vector3 Corner(float x, float z) => new(x, ramp.HeightAt(terrain, new System.Numerics.Vector3(x, 0f, z)), z);
        AddQuad(faces, surface, Corner(x0, z0), Corner(x1, z0), Corner(x1, z1), Corner(x0, z1));
    }

    /// <summary>
    /// Walls on every cell edge where this cell's ground stands above its neighbour's: Cliffs
    /// between levels, trapezoids beside Ramps, and sides down to below level 0 at the Map edge.
    /// </summary>
    private static void AddWalls(MapTerrain terrain, List<Vector3> solid, SurfaceTool surface)
    {
        Vector2 origin = terrain.Origin.ToGodot();
        float cell = MapTerrain.CellSize;
        for (int z = 0; z < terrain.CellsZ; z++)
        {
            for (int x = 0; x < terrain.CellsX; x++)
            {
                if (!terrain.IsInside(x, z))
                {
                    continue;
                }

                float x0 = origin.X + x * cell;
                float x1 = x0 + cell;
                float z0 = origin.Y + z * cell;
                float z1 = z0 + cell;
                AddWall(terrain, solid, surface, x, z, x - 1, z, new Vector2(x0, z1), new Vector2(x0, z0));
                AddWall(terrain, solid, surface, x, z, x + 1, z, new Vector2(x1, z0), new Vector2(x1, z1));
                AddWall(terrain, solid, surface, x, z, x, z - 1, new Vector2(x0, z0), new Vector2(x1, z0));
                AddWall(terrain, solid, surface, x, z, x, z + 1, new Vector2(x1, z1), new Vector2(x0, z1));
            }
        }
    }

    private static void AddWall(
        MapTerrain terrain, List<Vector3> solid, SurfaceTool surface, int x, int z, int nx, int nz, Vector2 a, Vector2 b)
    {
        int index = terrain.Index(x, z);
        float topA = CornerHeight(terrain, index, a);
        float topB = CornerHeight(terrain, index, b);
        bool neighbourInside = terrain.IsInside(nx, nz);
        float footA = neighbourInside ? CornerHeight(terrain, terrain.Index(nx, nz), a) : -EdgeDrop;
        float footB = neighbourInside ? CornerHeight(terrain, terrain.Index(nx, nz), b) : -EdgeDrop;
        if (topA <= footA + WallEpsilon && topB <= footB + WallEpsilon)
        {
            return;
        }

        footA = Math.Min(footA, topA);
        footB = Math.Min(footB, topB);
        // Wound the other way round from the tops, so the computed normal faces the neighbour.
        AddQuad(solid, surface,
            new Vector3(a.X, footA, a.Y), new Vector3(b.X, footB, b.Y), new Vector3(b.X, topB, b.Y), new Vector3(a.X, topA, a.Y));
    }

    /// <summary>The ground height of cell <paramref name="index"/> at one of its corners.</summary>
    private static float CornerHeight(MapTerrain terrain, int index, Vector2 corner)
    {
        MapRamp? ramp = terrain.RampAt(index);
        return ramp == null ? terrain.CellHeight(index) : ramp.HeightAt(terrain, new System.Numerics.Vector3(corner.X, 0f, corner.Y));
    }

    private static void AddQuad(List<Vector3>? faces, SurfaceTool surface, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        Vector3 normal = (c - a).Cross(b - a).Normalized();
        if (normal == Vector3.Zero)
        {
            normal = (d - a).Cross(c - a).Normalized();
        }

        Vector3[] triangles = { a, b, c, a, c, d };
        foreach (Vector3 vertex in triangles)
        {
            surface.SetNormal(normal);
            surface.AddVertex(vertex);
            faces?.Add(vertex);
        }
    }
}
