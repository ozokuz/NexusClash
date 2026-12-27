using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.World.Environments;

namespace NexusClash.World.Land;

/// <summary>
/// The meshes of the pieces in <see cref="LandLook.Pieces"/>, each put together so that all of it is drawn at once: the colours of its materials go into its corners.
/// Only what glows keeps a material of its own.
/// </summary>
internal sealed class LandPieces : IDisposable
{
    private readonly Node? _library;
    private readonly Material? _material;
    private readonly Dictionary<LandPieceDefinition, Mesh> _meshes = [];

    /// <param name="material">What the ground is drawn with, and all pieces too.</param>
    public LandPieces(LandLook look, Material? material)
    {
        _library = look.Pieces?.Instantiate();
        _material = material;
    }

    public void Dispose() => _library?.Free();

    /// <summary>How high <paramref name="definition"/> is at scale 1, in metres.</summary>
    public float HeightOf(LandPieceDefinition definition) => MeshOf(definition).GetAabb().End.Y;

    public Mesh MeshOf(LandPieceDefinition definition)
    {
        if (!_meshes.TryGetValue(definition, out Mesh? mesh))
        {
            Node piece = _library?.GetNodeOrNull(definition.Piece) ?? throw new InvalidOperationException($"The pieces of the land have no \"{definition.Piece}\".");
            _meshes[definition] = mesh = Join(piece, definition.LitAsGround, definition.Tint);
        }

        return mesh;
    }

    private ArrayMesh Join(Node piece, float litAsGround, Color tint)
    {
        List<Vector3> corners = [];
        List<Vector3> normals = [];
        List<Color> colours = [];
        ArrayMesh joined = new();
        List<(Godot.Collections.Array Arrays, Material Material)> glowing = [];
        foreach (MeshInstance3D part in piece.FindChildren("*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>())
        {
            for (int surface = 0; surface < part.Mesh.GetSurfaceCount(); surface++)
            {
                Godot.Collections.Array arrays = part.Mesh.SurfaceGetArrays(surface);
                var material = part.Mesh.SurfaceGetMaterial(surface) as BaseMaterial3D;
                if (material is { EmissionEnabled: true })
                {
                    glowing.Add((arrays, material));
                    continue;
                }

                Vector3[] at = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                Vector3[] facing = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                int[] order = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                Color colour = (material?.AlbedoColor ?? Colors.White) * tint;
                for (int i = 0; i < order.Length; i++)
                {
                    float shade = 0.9f + (LandNoise.Hash(corners.Count / 3, surface, 5) * 0.18f);
                    corners.Add(at[order[i]]);
                    normals.Add(facing[order[i]].Lerp(Vector3.Up, litAsGround).Normalized());
                    colours.Add(new Color(colour.R * shade, colour.G * shade, colour.B * shade));
                }
            }
        }

        if (corners.Count > 0)
        {
            Godot.Collections.Array arrays = [];
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = corners.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = colours.ToArray();
            joined.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            joined.SurfaceSetMaterial(joined.GetSurfaceCount() - 1, _material);
        }

        foreach ((Godot.Collections.Array arrays, Material material) in glowing)
        {
            joined.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            joined.SurfaceSetMaterial(joined.GetSurfaceCount() - 1, material);
        }

        return joined;
    }
}
