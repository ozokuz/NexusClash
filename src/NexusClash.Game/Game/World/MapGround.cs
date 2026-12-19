using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.World;

/// <summary>
/// The ground of a generated Map: stepped tops at each cell's Elevation level, sloped Ramps,
/// Cliff walls wherever ground drops to a lower neighbour, and sides falling away at the Map
/// edge. The walkable tops and Ramps come from the simulation's <see cref="WalkableGround"/>, which
/// is also the pathfinder's navmesh source; the walls here are only drawn and collided with.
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

        foreach (GroundQuad quad in WalkableGround.Quads(terrain))
        {
            AddQuad(faces, surface, quad.A.ToGodot(), quad.B.ToGodot(), quad.C.ToGodot(), quad.D.ToGodot());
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
