using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Ui.Kit;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Tools;

/// <summary>
/// Loads the player-colour building previews rendered by tools/render_build_previews.tscn,
/// reading BuildingDefinition.PreviewIcon first and falling back to the preview folder.
/// </summary>
public static class BuildPreviewSet
{
    public const string PreviewFolder = "res://Game/Ui/Hud/BuildBar/Previews";
    public const int PreviewWidth = 222;
    public const int PreviewHeight = 174;

    private static readonly Dictionary<DefinitionId, Texture2D> _cache = new();

    public static string ResourcePathFor(DefinitionId type) => $"{PreviewFolder}/{type}.png";

    /// <summary>The preview texture for <paramref name="type"/>, or null if not rendered.</summary>
    public static Texture2D? Get(DefinitionId type)
    {
        if (_cache.TryGetValue(type, out Texture2D? cached))
        {
            return cached;
        }

        Texture2D? tex = BuildingCatalog.Default.Find(type)?.PreviewIcon ?? UiIcons.LoadTexture(ResourcePathFor(type));
        if (tex != null)
        {
            _cache[type] = tex;
        }

        return tex;
    }

    public static void ClearCache()
    {
        _cache.Clear();
    }
}
