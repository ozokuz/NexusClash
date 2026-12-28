using Godot;

namespace NexusClash.World.Environments;

/// <summary>Editor-authored: one of the models the pieces of a <see cref="FillDefinition"/> are drawn as.</summary>
[GlobalClass]
public sealed partial class FillModelDefinition : Resource
{
    [Export] public PackedScene? Model { get; set; }

    /// <summary>How large it is drawn, as a share of the size of its file.</summary>
    [Export] public float Scale { get; set; } = 1f;

    /// <summary>What it looks like while it grows up again or was planted, a scene with a TreeGrowth; none for what looks the same all its life.</summary>
    [Export] public PackedScene? Growth { get; set; }
}
