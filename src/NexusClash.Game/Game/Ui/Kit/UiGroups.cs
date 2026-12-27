using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// Finds UI services through scene-tree groups instead of static instances: a dialog or the
/// match flow joins its group when it enters the tree and leaves it when its scene is freed,
/// so a lookup only ever sees the one living in the current tree.
/// </summary>
public static class UiGroups
{
    public static readonly StringName TooltipService = "ui_tooltip_service";
    public static readonly StringName SettingsPanel = "ui_settings_panel";
    public static readonly StringName ControlsOverlay = "ui_controls_overlay";
    public static readonly StringName FieldGuide = "ui_field_guide";
    public static readonly StringName MatchFlow = "ui_match_flow";

    /// <summary>What has the keyboard to itself now, so that keys read outside of input events, such as the camera's, do nothing.</summary>
    public static readonly StringName KeyboardHolder = "ui_keyboard_holder";

    /// <summary>The research screen while it is open.</summary>
    public static readonly StringName OpenResearch = "ui_open_research";

    /// <summary>True while something in <paramref name="context"/>'s tree is a <see cref="KeyboardHolder"/>.</summary>
    public static bool IsKeyboardTaken(Node context) => context.GetTree().GetFirstNodeInGroup(KeyboardHolder) != null;

    /// <summary>The first live <typeparamref name="T"/> in <paramref name="group"/> of <paramref name="context"/>'s tree.</summary>
    public static T? First<T>(Node? context, StringName group) where T : Node
    {
        if (context == null || !GodotObject.IsInstanceValid(context) || !context.IsInsideTree())
        {
            return null;
        }

        Godot.Collections.Array<Node> nodes = context.GetTree().GetNodesInGroup(group);
        using var freed = (Godot.Collections.Array)nodes;
        foreach (Node node in nodes)
        {
            if (node is T match && GodotObject.IsInstanceValid(match) && !match.IsQueuedForDeletion())
            {
                return match;
            }
        }

        return null;
    }

    /// <summary>
    /// Joins <paramref name="group"/> unless another live member already holds it, in which case
    /// <paramref name="node"/> frees itself and false is returned.
    /// </summary>
    public static bool JoinAsOnly(Node node, StringName group)
    {
        foreach (Node other in node.GetTree().GetNodesInGroup(group))
        {
            if (other != node && GodotObject.IsInstanceValid(other) && !other.IsQueuedForDeletion())
            {
                node.QueueFree();
                return false;
            }
        }

        node.AddToGroup(group);
        return true;
    }

    /// <summary>
    /// Instances <paramref name="scenePath"/> under <paramref name="parent"/> unless the tree
    /// already holds a live member of <paramref name="group"/>.
    /// </summary>
    public static T Ensure<T>(Node parent, StringName group, string scenePath) where T : Node
    {
        T? existing = First<T>(parent, group);
        if (existing != null)
        {
            return existing;
        }

        T node = UiKit.InstantiateScene<T>(scenePath);
        parent.AddChild(node);
        return node;
    }
}
