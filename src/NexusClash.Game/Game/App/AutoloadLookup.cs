using Godot;

namespace NexusClash.App;

/// <summary>
/// Resolves app-lifetime autoload nodes directly from the active SceneTree root by type,
/// avoiding string-path GetNode lookups while respecting root lifecycle and deletion state.
/// </summary>
public static class AutoloadLookup
{
    /// <summary>Finds the first live, non-queued child of the active SceneTree root matching <typeparamref name="T"/>.</summary>
    public static T? Find<T>(Node? context) where T : Node
    {
        SceneTree? tree = context != null && GodotObject.IsInstanceValid(context) && context.IsInsideTree()
            ? context.GetTree()
            : Engine.GetMainLoop() as SceneTree;
        Window? root = tree?.Root;
        if (root == null)
        {
            return null;
        }

        int childCount = root.GetChildCount();
        for (int i = 0; i < childCount; i++)
        {
            if (root.GetChild(i) is T match && GodotObject.IsInstanceValid(match) && !match.IsQueuedForDeletion())
            {
                return match;
            }
        }

        return null;
    }
}
