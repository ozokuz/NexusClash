using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Systems.Goods;

namespace NexusClash.Entities.Parcels;

/// <summary>Gives the meshes a parcel of each kind is made of, from parcels.tscn.</summary>
public static class ParcelMeshes
{
    /// <summary>In a scene of parcels.tscn, the mesh that takes the Good's colour.</summary>
    private const string TintedMesh = "Goods";

    /// <summary>The meshes of <paramref name="kind"/> in <paramref name="library"/>, each with its name and whether it takes the Good's colour.</summary>
    public static List<(string Name, Mesh Mesh, bool IsTinted)> Of(PackedScene library, ParcelKind kind)
    {
        Node made = library.Instantiate();
        List<(string, Mesh, bool)> meshes = [.. made.FindChild($"{kind}").GetChildren().OfType<MeshInstance3D>()
            .Select(part => ($"{part.Name}", part.Mesh, part.Name == TintedMesh))];
        made.Free();
        return meshes;
    }
}
