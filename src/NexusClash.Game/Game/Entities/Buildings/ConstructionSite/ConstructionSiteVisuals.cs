using Godot;

namespace NexusClash.Entities.Buildings.ConstructionSite;

/// <summary>
/// Controls the editor-authored Construction site visuals: foundation, four corner scaffold posts,
/// and a side-colored core that rises from 0% to 100% construction progress.
/// </summary>
public sealed partial class ConstructionSiteVisuals : Node3D
{
    private const float CoreMinHeight = 0.3f;
    private const float CoreMaxHeight = 1.35f;
    private const float FoundationTopY = 0.24f;

    [Export] private MeshInstance3D foundation = null!;
    [Export] private MeshInstance3D core = null!;
    [Export] private MeshInstance3D postNw = null!;
    [Export] private MeshInstance3D postNe = null!;
    [Export] private MeshInstance3D postSw = null!;
    [Export] private MeshInstance3D postSe = null!;

    /// <summary>Resizes the foundation, core footprint, and corner posts to match <paramref name="footprint"/>.</summary>
    public void ApplyFootprint(Vector2 footprint)
    {
        float fx = footprint.X;
        float fz = footprint.Y;

        if (foundation != null && GodotObject.IsInstanceValid(foundation))
        {
            foundation.Position = new Vector3(0f, 0.12f, 0f);
            foundation.Scale = new Vector3(fx - 0.15f, 0.24f, fz - 0.15f);
        }

        if (core != null && GodotObject.IsInstanceValid(core))
        {
            Vector3 coreScale = core.Scale;
            core.Scale = new Vector3(fx - 0.85f, coreScale.Y, fz - 0.85f);
        }

        float postX = fx * 0.5f - 0.2f;
        float postZ = fz * 0.5f - 0.2f;
        SetPostPosition(postNw, -postX, postZ);
        SetPostPosition(postNe, postX, postZ);
        SetPostPosition(postSw, -postX, -postZ);
        SetPostPosition(postSe, postX, -postZ);
    }

    /// <summary>Applies the owning side's side material to the rising construction core.</summary>
    public void ApplySideMaterial(StandardMaterial3D? sideMaterial)
    {
        if (sideMaterial == null || core == null || !GodotObject.IsInstanceValid(core))
        {
            return;
        }

        core.MaterialOverride = sideMaterial;
    }

    /// <summary>Updates the rising core height and position for <paramref name="progress"/> in [0, 1].</summary>
    public void SetProgress(float progress)
    {
        if (core == null || !GodotObject.IsInstanceValid(core))
        {
            return;
        }

        float clamped = Mathf.Clamp(progress, 0f, 1f);
        float height = Mathf.Lerp(CoreMinHeight, CoreMaxHeight, clamped);
        Vector3 scale = core.Scale;
        scale.Y = height;
        core.Scale = scale;
        core.Position = new Vector3(0f, FoundationTopY + height * 0.5f, 0f);
    }

    private static void SetPostPosition(MeshInstance3D? post, float x, float z)
    {
        if (post == null || !GodotObject.IsInstanceValid(post))
        {
            return;
        }

        post.Position = new Vector3(x, 0.85f, z);
    }
}
