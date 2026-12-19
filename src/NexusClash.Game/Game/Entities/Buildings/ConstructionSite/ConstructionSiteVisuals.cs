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

    [Export] private MeshInstance3D _foundation = null!;
    [Export] private MeshInstance3D _core = null!;
    [Export] private MeshInstance3D _postNw = null!;
    [Export] private MeshInstance3D _postNe = null!;
    [Export] private MeshInstance3D _postSw = null!;
    [Export] private MeshInstance3D _postSe = null!;

    /// <summary>Resizes the foundation, core footprint, and corner posts to match <paramref name="footprint"/>.</summary>
    public void ApplyFootprint(Vector2 footprint)
    {
        float fx = footprint.X;
        float fz = footprint.Y;

        if (_foundation != null && GodotObject.IsInstanceValid(_foundation))
        {
            _foundation.Position = new Vector3(0f, 0.12f, 0f);
            _foundation.Scale = new Vector3(fx - 0.15f, 0.24f, fz - 0.15f);
        }

        if (_core != null && GodotObject.IsInstanceValid(_core))
        {
            Vector3 coreScale = _core.Scale;
            _core.Scale = new Vector3(fx - 0.85f, coreScale.Y, fz - 0.85f);
        }

        float postX = fx * 0.5f - 0.2f;
        float postZ = fz * 0.5f - 0.2f;
        SetPostPosition(_postNw, -postX, postZ);
        SetPostPosition(_postNe, postX, postZ);
        SetPostPosition(_postSw, -postX, -postZ);
        SetPostPosition(_postSe, postX, -postZ);
    }

    /// <summary>Applies the owning side's side material to the rising construction core.</summary>
    public void ApplySideMaterial(StandardMaterial3D? sideMaterial)
    {
        if (sideMaterial == null || _core == null || !GodotObject.IsInstanceValid(_core))
        {
            return;
        }

        _core.MaterialOverride = sideMaterial;
    }

    /// <summary>Updates the rising core height and position for <paramref name="progress"/> in [0, 1].</summary>
    public void SetProgress(float progress)
    {
        if (_core == null || !GodotObject.IsInstanceValid(_core))
        {
            return;
        }

        float clamped = Mathf.Clamp(progress, 0f, 1f);
        float height = Mathf.Lerp(CoreMinHeight, CoreMaxHeight, clamped);
        Vector3 scale = _core.Scale;
        scale.Y = height;
        _core.Scale = scale;
        _core.Position = new Vector3(0f, FoundationTopY + height * 0.5f, 0f);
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
