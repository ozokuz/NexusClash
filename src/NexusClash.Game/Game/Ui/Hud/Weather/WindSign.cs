using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Weather;

/// <summary>An arrow that points on the screen where the wind of the coming Storm blows to, however the camera is turned.</summary>
public sealed partial class WindSign : Control
{
    private float _yaw;
    private float _angle = float.NaN;

    /// <summary>The way it points on the screen, clockwise from the right, in radians.</summary>
    public float Angle => _angle;

    /// <summary>Points along a wind that blows towards <paramref name="yaw"/>; null hides it.</summary>
    public void Show(float? yaw)
    {
        Visible = yaw != null;
        _yaw = yaw ?? 0f;
        Turn();
    }

    public override void _Process(double delta)
    {
        if (Visible)
        {
            Turn();
        }
    }

    private void Turn()
    {
        Basis camera = GetViewport()?.GetCamera3D()?.GlobalBasis ?? Basis.Identity;
        Vector3 wind = new(Mathf.Sin(_yaw), 0f, Mathf.Cos(_yaw));
        Vector3 down = new Vector3(camera.Z.X, 0f, camera.Z.Z).Normalized();
        float angle = Mathf.Atan2(wind.Dot(down), wind.Dot(camera.X));
        if (!Mathf.IsEqualApprox(angle, _angle))
        {
            _angle = angle;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        Color colour = UiTheme.Palette("wind");
        float radius = Mathf.Min(Size.X, Size.Y) * 0.5f;
        DrawSetTransform(Size * 0.5f, _angle);
        DrawLine(new Vector2(-radius, 0f), new Vector2(radius * 0.5f, 0f), colour, 2f, true);
        DrawLine(new Vector2(-radius * 0.75f, -radius * 0.55f), new Vector2(radius * 0.05f, -radius * 0.55f), colour, 1.4f, true);
        DrawLine(new Vector2(-radius * 0.75f, radius * 0.55f), new Vector2(radius * 0.05f, radius * 0.55f), colour, 1.4f, true);
        DrawColoredPolygon([new Vector2(radius, 0f), new Vector2(radius * 0.25f, -radius * 0.5f), new Vector2(radius * 0.25f, radius * 0.5f)], colour);
    }
}
