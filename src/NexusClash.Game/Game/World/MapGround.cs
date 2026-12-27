using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Environments;
using NexusClash.World.Land;

namespace NexusClash.World;

/// <summary>
/// The ground of a generated Map: stepped tops at each cell's Elevation level, sloped Ramps,
/// Cliff walls wherever ground drops to a lower neighbour, and sides falling away at the Map
/// edge. The walkable tops and Ramps come from the simulation's <see cref="WalkableGround"/>, which
/// is also the pathfinder's navmesh source; the walls here are only drawn and collided with. What is
/// drawn of it comes from the Environment's <see cref="LandLook"/> (<see cref="LandMesh"/>), or is this same plain shape without one.
/// </summary>
public sealed partial class MapGround : StaticBody3D
{
    /// <summary>How far the slab's sides drop below level 0 at the Map edge.</summary>
    public const float EdgeDrop = 1f;

    private const float WallEpsilon = 0.001f;

    /// <param name="material">What all of it is drawn with.</param>
    /// <param name="land">How it is drawn; null for its plain shape.</param>
    public static MapGround Create(MapTerrain terrain, Material? material, LandMesh? land = null)
    {
        MapGround ground = new() { Name = "Ground" };
        List<Vector3> faces = new();
        SurfaceTool surface = new();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        foreach (GroundQuad quad in WalkableGround.Quads(terrain))
        {
            AddQuad(faces, surface, quad.A.ToGodot(), quad.B.ToGodot(), quad.C.ToGodot(), quad.D.ToGodot());
        }

        List<Vector3> solid = new(faces);
        AddWalls(terrain, solid, surface);

        ArrayMesh plain = surface.Commit();
        Node3D drawn = land == null ? new MeshInstance3D { Mesh = plain, MaterialOverride = material } : Draw(land, material);
        drawn.Name = "GroundMesh";
        ground.AddChild(drawn);
        ground.AddChild(new CollisionShape3D
        {
            Name = "CollisionShape3D",
            Shape = new ConcavePolygonShape3D { Data = solid.ToArray(), BackfaceCollision = true }
        });
        return ground;
    }

    private static Node3D Draw(LandMesh land, Material? material)
    {
        Node3D drawn = new();
        foreach (LandMesh.Part part in land.Build())
        {
            drawn.AddChild(new MeshInstance3D
            {
                Mesh = part.Mesh,
                MaterialOverride = material,
                // Only one side of a Cliff is drawn, but the sun may stand behind it.
                CastShadow = part.CastsShadow ? GeometryInstance3D.ShadowCastingSetting.DoubleSided : GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        return drawn;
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
        float topA = HeightAt(terrain, index, a);
        float topB = HeightAt(terrain, index, b);
        bool neighbourInside = terrain.IsInside(nx, nz);
        float footA = neighbourInside ? HeightAt(terrain, terrain.Index(nx, nz), a) : -EdgeDrop;
        float footB = neighbourInside ? HeightAt(terrain, terrain.Index(nx, nz), b) : -EdgeDrop;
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
    internal static float HeightAt(MapTerrain terrain, int index, Vector2 corner)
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
