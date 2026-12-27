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

    /// <param name="material">What all of it is drawn with.</param>
    /// <param name="land">How it is drawn; null for its plain shape.</param>
    public static MapGround Create(MapTerrain terrain, Material? material, LandMesh? land = null)
    {
        List<Vector3> corners = [];
        foreach (GroundQuad quad in WalkableGround.Quads(terrain))
        {
            AddQuad(corners, quad.A.ToGodot(), quad.B.ToGodot(), quad.C.ToGodot(), quad.D.ToGodot());
        }

        AddWalls(terrain, corners);

        MapGround ground = new() { Name = "Ground" };
        Node3D drawn = land == null ? new MeshInstance3D { Mesh = PlainMesh(corners), MaterialOverride = material } : Draw(land, material);
        drawn.Name = "GroundMesh";
        ground.AddChild(drawn);
        ground.AddChild(new CollisionShape3D
        {
            Name = "CollisionShape3D",
            Shape = new ConcavePolygonShape3D { Data = corners.ToArray(), BackfaceCollision = true }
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
    private static void AddWalls(MapTerrain terrain, List<Vector3> corners)
    {
        for (int z = 0; z < terrain.CellsZ; z++)
        {
            for (int x = 0; x < terrain.CellsX; x++)
            {
                foreach (CliffWall wall in CliffWall.Of(terrain, x, z, _ => -EdgeDrop))
                {
                    // Wound the other way round from the tops, so that it faces the neighbour.
                    AddQuad(corners, At(wall.A, wall.FootA), At(wall.B, wall.FootB), At(wall.B, wall.TopB), At(wall.A, wall.TopA));
                }
            }
        }

        static Vector3 At(Vector2 corner, float height) => new(corner.X, height, corner.Y);
    }

    /// <summary>The ground height of cell <paramref name="index"/> at one of its corners.</summary>
    internal static float HeightAt(MapTerrain terrain, int index, Vector2 corner)
    {
        MapRamp? ramp = terrain.RampAt(index);
        return ramp == null ? terrain.CellHeight(index) : ramp.HeightAt(terrain, new System.Numerics.Vector3(corner.X, 0f, corner.Y));
    }

    private static void AddQuad(List<Vector3> corners, Vector3 a, Vector3 b, Vector3 c, Vector3 d) => corners.AddRange([a, b, c, a, c, d]);

    private static ArrayMesh PlainMesh(List<Vector3> corners)
    {
        Facets facets = new();
        for (int i = 0; i < corners.Count; i += 3)
        {
            (Vector3 a, Vector3 b, Vector3 c) = (corners[i], corners[i + 1], corners[i + 2]);
            facets.Add(a, b, c, Facets.NormalOf(a, b, c), Colors.White, 0f);
        }

        return facets.ToMesh();
    }
}
