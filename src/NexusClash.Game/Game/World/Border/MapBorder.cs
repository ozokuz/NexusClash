using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Systems.Construction;

namespace NexusClash.World.Border;

/// <summary>
/// The line on the exact edge of the Map, whatever its shape. It shows only while the player places something: clear near that, and faint further along. It lies on the ground and knows nothing
/// of how that is drawn.
/// </summary>
public sealed partial class MapBorder : MeshInstance3D
{
    private const string ShaderPath = "res://Game/World/Border/map_border.gdshader";

    /// <summary>Half as wide as the line is, and how far it lies over the ground, in metres.</summary>
    private const float HalfWidth = 0.09f;
    private const float Lift = 0.03f;

    /// <summary>It is drawn before the Fog of war (-10), which then covers it.</summary>
    private const int UnderFog = -11;

    private static readonly StringName _placed = "placed";

    private ShaderMaterial _material = null!;
    private BuildingPlacementController? _placement;

    /// <summary>Near where the line is clear now; null while it is hidden.</summary>
    public Vector3? ClearNear { get; private set; }

    public static MapBorder Create(MapTerrain terrain, Color colour)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        ShaderMaterial material = new() { Shader = GD.Load<Shader>(ShaderPath), RenderPriority = UnderFog };
        material.SetShaderParameter("colour", colour);
        return new MapBorder
        {
            Name = "MapBorder",
            Mesh = LineRound(terrain),
            MaterialOverride = material,
            _material = material,
            CastShadow = ShadowCastingSetting.Off,
            Visible = false,
        };
    }

    public void Follow(BuildingPlacementController placement) => _placement = placement;

    public override void _Process(double delta)
    {
        Vector3? now = _placement?.PlacedAt;
        if (now != ClearNear)
        {
            ClearNear = now;
            Visible = now.HasValue;
            if (now is Vector3 at)
            {
                _material.SetShaderParameter(_placed, at);
            }
        }
    }

    /// <summary>The sides of cells that have the Map on one side only, each from one corner to the next at the height of the Map there.</summary>
    internal static IEnumerable<(Vector3 From, Vector3 To)> Sides(MapTerrain terrain)
    {
        for (int z = 0; z < terrain.CellsZ; z++)
        {
            for (int x = 0; x < terrain.CellsX; x++)
            {
                if (!terrain.IsInside(x, z))
                {
                    continue;
                }

                int cell = terrain.Index(x, z);
                Vector2 low = terrain.Origin.ToGodot() + (new Vector2(x, z) * MapTerrain.CellSize);
                Vector2 high = low + (Vector2.One * MapTerrain.CellSize);
                if (!terrain.IsInside(x - 1, z))
                {
                    yield return (At(cell, low), At(cell, new Vector2(low.X, high.Y)));
                }

                if (!terrain.IsInside(x + 1, z))
                {
                    yield return (At(cell, new Vector2(high.X, low.Y)), At(cell, high));
                }

                if (!terrain.IsInside(x, z - 1))
                {
                    yield return (At(cell, low), At(cell, new Vector2(high.X, low.Y)));
                }

                if (!terrain.IsInside(x, z + 1))
                {
                    yield return (At(cell, new Vector2(low.X, high.Y)), At(cell, high));
                }
            }
        }

        Vector3 At(int cell, Vector2 corner) => new(corner.X, MapGround.HeightAt(terrain, cell, corner), corner.Y);
    }

    private static ArrayMesh LineRound(MapTerrain terrain)
    {
        List<Vector3> corners = [];
        List<Vector2> across = [];
        foreach ((Vector3 from, Vector3 to) in Sides(terrain))
        {
            Vector3 aside = new Vector3(to.Z - from.Z, 0f, from.X - to.X).Normalized() * HalfWidth;
            Vector3 up = Vector3.Up * Lift;
            corners.AddRange([from - aside + up, to - aside + up, to + aside + up, from - aside + up, to + aside + up, from + aside + up]);
            across.AddRange([Vector2.Left, Vector2.Left, Vector2.Right, Vector2.Left, Vector2.Right, Vector2.Right]);
        }

        Godot.Collections.Array arrays = [];
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = corners.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = across.ToArray();
        ArrayMesh mesh = new();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
