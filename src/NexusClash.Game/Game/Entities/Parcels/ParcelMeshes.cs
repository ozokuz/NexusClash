using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Systems.Goods;

namespace NexusClash.Entities.Parcels;

/// <summary>Gives the meshes a parcel of each kind is made of, from parcels.tscn. It keeps them: making the library takes far longer than drawing from it.</summary>
public static class ParcelMeshes
{
    private static readonly Dictionary<(string Library, ParcelKind Kind), List<(string Name, Mesh Mesh, bool IsTinted)>> _known = [];

    /// <summary>In a scene of parcels.tscn, the mesh that takes the Good's colour.</summary>
    private const string TintedMesh = "Goods";

    /// <summary>The meshes of <paramref name="kind"/> in <paramref name="library"/>, each with its name and whether it takes the Good's colour.</summary>
    public static IReadOnlyList<(string Name, Mesh Mesh, bool IsTinted)> Of(PackedScene library, ParcelKind kind)
    {
        if (_known.TryGetValue((library.ResourcePath, kind), out List<(string, Mesh, bool)>? known))
        {
            return known;
        }

        Node made = library.Instantiate();
        List<(string, Mesh, bool)> meshes = [.. made.FindChild($"{kind}").GetChildren().OfType<MeshInstance3D>()
            .Select(part => ($"{part.Name}", part.Mesh, part.Name == TintedMesh))];
        made.Free();
        _known.Add((library.ResourcePath, kind), meshes);
        return meshes;
    }
}
