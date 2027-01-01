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
    private readonly List<Vector2> _beyond = [];

    public int Count => _corners.Count / 3;

    public static Vector3 NormalOf(Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 normal = (c - a).Cross(b - a);
        return normal.LengthSquared() > 1e-12f ? normal.Normalized() : Vector3.Up;
    }

    /// <param name="haze">How far it has faded to the haze.</param>
    /// <param name="faded">How far it has lost its colour (<see cref="Border.BeyondMap"/>). Give it to all facets of a part or to none.</param>
    public void Add(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Color colour, float haze, float? faded = null)
    {
        colour.A = 1f - haze;
        foreach (Vector3 corner in (ReadOnlySpan<Vector3>)[a, b, c])
        {
            _corners.Add(corner);
            _normals.Add(normal);
            _colours.Add(colour);
            if (faded is float share)
            {
                _beyond.Add(new Vector2(0f, share));
            }
        }
    }

    /// <summary>The colours as the mesh of <see cref="ToMesh"/> stores them.</summary>
    public byte[] ColourBytes() => [.. _colours.SelectMany(colour => new[] { colour.R, colour.G, colour.B, colour.A }).Select(part => (byte)Math.Clamp((int)(part * 255f), 0, 255))];

    public ArrayMesh ToMesh()
    {
        ArrayMesh mesh = new();
        Replace(mesh);
        return mesh;
    }

    /// <summary>Makes these the facets of <paramref name="mesh"/>, in place of those it has.</summary>
    public void Replace(ArrayMesh mesh)
    {
        Godot.Collections.Array arrays = [];
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _corners.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _colours.ToArray();
        if (_beyond.Count > 0)
        {
            arrays[(int)Mesh.ArrayType.TexUV] = _beyond.ToArray();
        }

        mesh.ClearSurfaces();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
    }
}
