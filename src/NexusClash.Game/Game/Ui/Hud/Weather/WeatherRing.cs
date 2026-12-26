using Godot;
using NexusClash.Simulation.Weather;
using NexusClash.World.Environments;

namespace NexusClash.Ui.Hud.Weather;

/// <summary>A ring that fills over a phase of the Weather cycle, with a sign in it that tells the phases apart without their colour: a sun in the Calm, and what the coming Storm brings (<see cref="StormSign"/>), with more of it once it is on.</summary>
public sealed partial class WeatherRing : Control
{
    [Export] private Color _calm = Colors.White;
    [Export] private Color _omen = Colors.White;
    [Export] private Color _storm = Colors.White;
    [Export] private Color _track = Colors.Black;

    private WeatherPhase _phase;
    private StormSign _sign;
    private float _share;

    public WeatherPhase Phase => _phase;
    public float Share => _share;
    public StormSign Sign => _sign;

    /// <summary>The colour of <paramref name="phase"/>.</summary>
    public Color ColorOf(WeatherPhase phase) => phase switch { WeatherPhase.Calm => _calm, WeatherPhase.Omen => _omen, _ => _storm };

    /// <summary>Shows <paramref name="phase"/> with <paramref name="share"/> of it over, and <paramref name="sign"/> for the Storm.</summary>
    public void Show(WeatherPhase phase, float share, StormSign sign)
    {
        if (phase != _phase || sign != _sign || Mathf.Abs(share - _share) > 0.002f)
        {
            (_phase, _share, _sign) = (phase, share, sign);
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
        bool isOn = _phase == WeatherPhase.Storm;
        if (_phase == WeatherPhase.Calm)
        {
            DrawCircle(middle, 3.6f * unit, colour);
            DrawRays(middle, 5.2f * unit, 7.6f * unit, colour, unit);
        }
        else if (_sign == StormSign.Sun)
        {
            DrawCircle(middle, 3f * unit, colour);
            DrawArc(middle, 5f * unit, 0f, Mathf.Tau, 24, colour, 1.3f * unit, true);
            if (isOn)
            {
                DrawRays(middle, 6.2f * unit, 9f * unit, colour, unit);
            }
        }
        else if (_sign == StormSign.Dust)
        {
            for (int line = isOn ? -2 : -1; line <= (isOn ? 2 : 1); line++)
            {
                float x = (line % 2 == 0 ? -1f : 1f) * unit;
                float y = line * 2.8f * unit;
                DrawPolyline([middle + new Vector2(x - (5f * unit), y), middle + new Vector2(x - (1.7f * unit), y - (1.3f * unit)), middle + new Vector2(x + (1.7f * unit), y + (0.6f * unit)), middle + new Vector2(x + (5f * unit), y - (0.7f * unit))], colour, 1.4f * unit, true);
            }
        }
        else
        {
            DrawCloud(middle, colour, unit);
        }
    }

    private void DrawRays(Vector2 middle, float from, float to, Color colour, float unit)
    {
        for (int i = 0; i < 8; i++)
        {
            Vector2 ray = Vector2.Right.Rotated(Mathf.Tau * i / 8f);
            DrawLine(middle + (ray * from), middle + (ray * to), colour, 1.4f * unit, true);
        }
    }

    private void DrawCloud(Vector2 middle, Color colour, float unit)
    {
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
