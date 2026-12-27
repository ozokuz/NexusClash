using System.Collections.Generic;
using System.Linq;
using Godot;

namespace NexusClash.App;

/// <summary>Takes single meshes out of exported models, for what draws many of them at once or needs a mesh rather than a scene. It keeps them.</summary>
public static class ModelMeshes
{
    private static readonly Dictionary<(string Model, string Name), Mesh> _known = [];

    /// <summary>The mesh called <paramref name="name"/> in <paramref name="model"/>.</summary>
    public static Mesh Of(PackedScene model, string name = "Body")
    {
        if (_known.TryGetValue((model.ResourcePath, name), out Mesh? known))
        {
            return known;
        }

        Node made = model.Instantiate();
        Mesh mesh = made.FindChildren(name, nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>().First().Mesh;
        made.Free();
        _known.Add((model.ResourcePath, name), mesh);
        return mesh;
    }
}
