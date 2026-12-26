using Godot;
using NexusClash.Simulation.Weather;

namespace NexusClash.Ui.Hud.Weather;

/// <summary>A ring that fills over a phase of the Weather cycle, with a sign in it that tells the phases apart without their colour: a sun, a cloud, and a cloud with lightning.</summary>
public sealed partial class WeatherRing : Control
{
    [Export] private Color _calm = Colors.White;
    [Export] private Color _omen = Colors.White;
    [Export] private Color _storm = Colors.White;
    [Export] private Color _track = Colors.Black;

    private WeatherPhase _phase;
    private float _share;

    public WeatherPhase Phase => _phase;
    public float Share => _share;

    /// <summary>The colour of <paramref name="phase"/>.</summary>
    public Color ColorOf(WeatherPhase phase) => phase switch { WeatherPhase.Calm => _calm, WeatherPhase.Omen => _omen, _ => _storm };

    /// <summary>Shows <paramref name="phase"/> with <paramref name="share"/> of it over.</summary>
    public void Show(WeatherPhase phase, float share)
    {
        if (phase != _phase || Mathf.Abs(share - _share) > 0.002f)
        {
            (_phase, _share) = (phase, share);
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        Vector2 middle = Size * 0.5f;
        float radius = (Mathf.Min(Size.X, Size.Y) * 0.5f) - 2f;
        Color colour = ColorOf(_phase);
        DrawArc(middle, radius, 0f, Mathf.Tau, 40, _track, 3f, true);
        if (_share > 0f)
        {
            DrawArc(middle, radius, -Mathf.Pi * 0.5f, (-Mathf.Pi * 0.5f) + (Mathf.Tau * Mathf.Min(_share, 1f)), 40, colour, 3f, true);
        }

        float unit = radius / 13f;
        if (_phase == WeatherPhase.Calm)
        {
            DrawCircle(middle, 3.6f * unit, colour);
            for (int i = 0; i < 8; i++)
            {
                Vector2 ray = Vector2.Right.Rotated(Mathf.Tau * i / 8f);
                DrawLine(middle + (ray * 5.2f * unit), middle + (ray * 7.6f * unit), colour, 1.4f * unit, true);
            }

            return;
        }

        Vector2 cloud = middle + new Vector2(0f, _phase == WeatherPhase.Storm ? -2.4f * unit : 0f);
        DrawCircle(cloud + new Vector2(-3.4f * unit, 1f * unit), 2.7f * unit, colour);
        DrawCircle(cloud + new Vector2(0f, -1.2f * unit), 3.6f * unit, colour);
        DrawCircle(cloud + new Vector2(3.6f * unit, 0.8f * unit), 2.9f * unit, colour);
        DrawRect(new Rect2(cloud + new Vector2(-3.4f * unit, 0.6f * unit), new Vector2(7f * unit, 3.1f * unit)), colour);
        if (_phase == WeatherPhase.Storm)
        {
            DrawPolyline([middle + new Vector2(1.2f * unit, 1.6f * unit), middle + new Vector2(-1.2f * unit, 4.8f * unit), middle + new Vector2(1f * unit, 4.8f * unit), middle + new Vector2(-1f * unit, 8.4f * unit)], colour, 1.6f * unit, true);
        }
    }
}
