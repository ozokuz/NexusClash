using System.Collections.Generic;
using System.Linq;
using Godot;

namespace NexusClash.Entities.Deposits;

/// <summary>
/// A model that Deposits are drawn as, put together into one mesh with one material, so that all that look alike are one draw call:
/// the colours of its materials go into its corners, and so do their glow and roughness. It keeps its triangles, to tell what a click meets.
/// </summary>
internal sealed class DepositShape
{
    private const string MaterialPath = "res://Game/Entities/Deposits/deposit_material.tres";

    private static Material? _material;

    private readonly Vector3[] _corners;
    private readonly int[] _order;

    private DepositShape(ArrayMesh mesh, Vector3[] corners, int[] order)
    {
        Mesh = mesh;
        _corners = corners;
        _order = order;
        Bounds = mesh.GetAabb();
    }

    public Mesh Mesh { get; }

    /// <summary>The room it takes.</summary>
    public Aabb Bounds { get; }

    /// <summary>Joins every mesh of <paramref name="model"/>, which stands at <paramref name="place"/>.</summary>
    public static DepositShape Join(Node3D model, Transform3D place)
    {
        List<Vector3> corners = [];
        List<Vector3> normals = [];
        List<Color> colours = [];
        List<Vector2> looks = [];
        List<int> order = [];
        IEnumerable<MeshInstance3D> parts = model.FindChildren("*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>();
        foreach (MeshInstance3D part in model is MeshInstance3D self ? parts.Prepend(self) : parts)
        {
            Transform3D at = place * PlaceIn(model, part);
            for (int surface = 0; surface < part.Mesh.GetSurfaceCount(); surface++)
            {
                using Godot.Collections.Array arrays = part.Mesh.SurfaceGetArrays(surface);
                var material = part.Mesh.SurfaceGetMaterial(surface) as BaseMaterial3D;
                Vector3[] points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                Color colour = material?.AlbedoColor ?? Colors.White;
                Vector2 look = new(material is { EmissionEnabled: true } ? GlowOf(material) : 0f, material?.Roughness ?? 1f);
                int first = corners.Count;
                corners.AddRange(points.Select(point => at * point));
                normals.AddRange(arrays[(int)Mesh.ArrayType.Normal].AsVector3Array().Select(normal => (at.Basis * normal).Normalized()));
                colours.AddRange(material is { VertexColorUseAsAlbedo: true } ? arrays[(int)Mesh.ArrayType.Color].AsColorArray() : Enumerable.Repeat(colour, points.Length));
                looks.AddRange(Enumerable.Repeat(look, points.Length));
                order.AddRange(arrays[(int)Mesh.ArrayType.Index].AsInt32Array().Select(corner => first + corner));
            }
        }

        using Godot.Collections.Array joined = [];
        joined.Resize((int)Mesh.ArrayType.Max);
        joined[(int)Mesh.ArrayType.Vertex] = corners.ToArray();
        joined[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        joined[(int)Mesh.ArrayType.Color] = colours.ToArray();
        joined[(int)Mesh.ArrayType.TexUV] = looks.ToArray();
        joined[(int)Mesh.ArrayType.Index] = order.ToArray();
        ArrayMesh mesh = new();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, joined);
        mesh.SurfaceSetMaterial(0, _material ??= ResourceLoader.Load<Material>(MaterialPath));
        return new DepositShape(mesh, [.. corners], [.. order]);
    }

    /// <summary>How far along <paramref name="direction"/> from <paramref name="from"/> a ray meets it, in lengths of <paramref name="direction"/>; null when it doesn't.</summary>
    public float? Meet(Vector3 from, Vector3 direction)
    {
        float? nearest = null;
        for (int i = 0; i < _order.Length; i += 3)
        {
            Vector3 corner = _corners[_order[i]];
            Vector3 one = _corners[_order[i + 1]] - corner;
            Vector3 other = _corners[_order[i + 2]] - corner;
            Vector3 across = direction.Cross(other);
            float facing = one.Dot(across);
            if (Mathf.IsZeroApprox(facing))
            {
                continue;
            }

            Vector3 offset = from - corner;
            float u = offset.Dot(across) / facing;
            Vector3 up = offset.Cross(one);
            float v = direction.Dot(up) / facing;
            float distance = other.Dot(up) / facing;
            if (u >= 0f && v >= 0f && u + v <= 1f && distance >= 0f && !(distance >= nearest))
            {
                nearest = distance;
            }
        }

        return nearest;
    }

    private static Transform3D PlaceIn(Node3D model, Node3D part)
    {
        Transform3D place = Transform3D.Identity;
        for (Node3D node = part; node != model; node = node.GetParentNode3D())
        {
            place = node.Transform * place;
        }

        return place;
    }

    /// <summary>How much more light <paramref name="material"/> gives than it has colour.</summary>
    private static float GlowOf(BaseMaterial3D material) =>
        material.Emission.SrgbToLinear().Luminance * material.EmissionEnergyMultiplier / Mathf.Max(0.001f, material.AlbedoColor.SrgbToLinear().Luminance);
}
