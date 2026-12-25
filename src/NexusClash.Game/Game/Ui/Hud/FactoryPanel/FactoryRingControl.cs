using Godot;

namespace NexusClash.Ui.Hud.FactoryPanel;

/// <summary>
/// Custom 2D control that draws the circular progress ring for ProductionBuildingPanelView,
/// in the colours of the FactoryRing theme type.
/// </summary>
public sealed partial class FactoryRingControl : Control
{
    public const string ThemeType = "FactoryRing";

    public float Progress;

    /// <summary>Waiting or paused: the ring reads amber instead of teal.</summary>
    public bool IsWaiting;

    public Color DiscColor => GetThemeColor("disc", ThemeType);
    public Color TrackColor => GetThemeColor(IsWaiting ? "track_waiting" : "track", ThemeType);
    public Color ProgressColor => GetThemeColor(IsWaiting ? "progress_waiting" : "progress", ThemeType);

    public override void _Draw()
    {
        Vector2 center = Size * 0.5f;
        float radius = Mathf.Min(Size.X, Size.Y) * 0.5f - 2f;
        if (radius <= 2f)
        {
            return;
        }

        DrawCircle(center, radius, DiscColor);
        DrawArc(center, radius - 2f, 0f, Mathf.Tau, 48, TrackColor, 4f, true);
        if (Progress > 0.001f)
        {
            float startAngle = -Mathf.Pi * 0.5f;
            float endAngle = startAngle + Mathf.Clamp(Progress, 0f, 1f) * Mathf.Tau;
            DrawArc(center, radius - 2f, startAngle, endAngle, 48, ProgressColor, 4f, true);
        }
    }
}
