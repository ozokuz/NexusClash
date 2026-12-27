using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace NexusClash.World.Land;

/// <summary>The facets of one part, each with a normal and a colour of its own.</summary>
internal sealed class Facets
{
    private readonly List<Vector3> _corners = [];
    private readonly List<Vector3> _normals = [];
    private readonly List<Color> _colours = [];

    public int Count => _corners.Count / 3;

    public static Vector3 NormalOf(Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 normal = (c - a).Cross(b - a);
        return normal.LengthSquared() > 1e-12f ? normal.Normalized() : Vector3.Up;
    }

    public void Add(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Color colour, float haze)
    {
        colour.A = 1f - haze;
        foreach (Vector3 corner in (ReadOnlySpan<Vector3>)[a, b, c])
        {
            _corners.Add(corner);
            _normals.Add(normal);
            _colours.Add(colour);
        }
    }

    /// <summary>The colours as the mesh of <see cref="ToMesh"/> stores them.</summary>
    public byte[] ColourBytes() => [.. _colours.SelectMany(colour => new[] { colour.R, colour.G, colour.B, colour.A }).Select(part => (byte)Math.Clamp((int)(part * 255f), 0, 255))];

    public ArrayMesh ToMesh()
    {
        Godot.Collections.Array arrays = [];
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _corners.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _colours.ToArray();
        ArrayMesh mesh = new();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
