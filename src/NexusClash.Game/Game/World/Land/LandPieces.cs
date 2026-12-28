using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.World.Environments;

namespace NexusClash.World.Land;

/// <summary>
/// The meshes of the pieces in <see cref="LandLook.Pieces"/>, each put together so that all of it is drawn at once: the colours of its materials go into its corners,
/// and so does how strongly they glow.
/// </summary>
internal sealed class LandPieces : IDisposable
{
    /// <summary>How much of its glow a crystal has at its foot, for that at its tip.</summary>
    private const float GlowAtFoot = 0.12f;

    private readonly Node? _library;
    private readonly Material? _material;
    private readonly LandLook _look;
    private readonly Dictionary<LandPieceDefinition, Mesh> _meshes = [];

    /// <param name="material">What the ground is drawn with, and all pieces too.</param>
    public LandPieces(LandLook look, Material? material)
    {
        _look = look;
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
            _meshes[definition] = mesh = Join(piece, definition);
        }

        return mesh;
    }

    private ArrayMesh Join(Node piece, LandPieceDefinition definition)
    {
        List<Vector3> corners = [];
        List<Vector3> normals = [];
        List<Color> colours = [];
        List<float> glows = [];
        Color tint = Array.IndexOf(_look.Scenery, definition) >= 0 ? _look.SceneryTint : Colors.Transparent;
        foreach (MeshInstance3D part in piece.FindChildren("*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>())
        {
            for (int surface = 0; surface < part.Mesh.GetSurfaceCount(); surface++)
            {
                Godot.Collections.Array arrays = part.Mesh.SurfaceGetArrays(surface);
                var material = part.Mesh.SurfaceGetMaterial(surface) as BaseMaterial3D;
                Vector3[] at = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                Vector3[] facing = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                int[] order = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                Color colour = material?.AlbedoColor ?? Colors.White;
                float glow = material is { EmissionEnabled: true } ? GlowOf(material) * definition.Glow : 0f;
                colour = glow > 0f ? colour : (colour * definition.Tint).Lerp(tint with { A = 1f }, tint.A);
                for (int i = 0; i < order.Length; i++)
                {
                    float shade = 0.9f + (LandNoise.Hash(corners.Count / 3, surface, 5) * 0.18f);
                    corners.Add(at[order[i]]);
                    normals.Add(facing[order[i]].Lerp(Vector3.Up, definition.LitAsGround).Normalized());
                    colours.Add(colour.Shaded(shade));
                    glows.Add(glow);
                }
            }
        }

        Godot.Collections.Array joined = [];
        joined.Resize((int)Mesh.ArrayType.Max);
        joined[(int)Mesh.ArrayType.Vertex] = corners.ToArray();
        joined[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        joined[(int)Mesh.ArrayType.Color] = colours.ToArray();
        if (glows.Exists(glow => glow > 0f))
        {
            float top = corners.Max(corner => corner.Y);
            joined[(int)Mesh.ArrayType.TexUV] = corners.Select((corner, i) => new Vector2(glows[i] * Mathf.Lerp(GlowAtFoot, 1f, Mathf.Clamp(corner.Y / top, 0f, 1f)), 0f)).ToArray();
        }

        ArrayMesh mesh = new();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, joined);
        mesh.SurfaceSetMaterial(0, _material);
        return mesh;
    }

    /// <summary>How much more light <paramref name="material"/> gives than it has colour.</summary>
    private static float GlowOf(BaseMaterial3D material) =>
        material.Emission.SrgbToLinear().Luminance * material.EmissionEnergyMultiplier / Mathf.Max(0.001f, material.AlbedoColor.SrgbToLinear().Luminance);
}
