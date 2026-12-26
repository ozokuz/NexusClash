using Godot;

namespace NexusClash.Entities.Buildings;

/// <summary>What an HQ looks like at one Tier, authored in a scene of TierLooks/. It fits the HQ's own footprint, which never changes.</summary>
public sealed partial class TierLook : Node3D
{
    /// <summary>The meshes in the colour of its Side.</summary>
    [Export] public MeshInstance3D[] SideMeshes { get; set; } = [];

    /// <summary>How high above the ground its health bar hangs.</summary>
    [Export] public float HealthBarHeight { get; set; } = 3.7f;
}
