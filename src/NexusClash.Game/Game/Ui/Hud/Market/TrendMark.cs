using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Market;

/// <summary>Where a price is going: a triangle up or down, or nothing while it stays about the same.</summary>
public sealed partial class TrendMark : Control
{
    private int _trend;
    private bool _isOnRow;

    /// <summary>Whether its row is the selected one, which is as light as this else is.</summary>
    public bool IsOnRow
    {
        get => _isOnRow;
        set
        {
            if (value != _isOnRow)
            {
                _isOnRow = value;
                QueueRedraw();
            }
        }
    }

    /// <summary>1 for up, -1 for down, 0 for neither.</summary>
    public int Trend
    {
        get => _trend;
        set
        {
            if (value != _trend)
            {
                _trend = value;
                QueueRedraw();
            }
        }
    }

    public override void _Draw()
    {
        if (_trend == 0)
        {
            return;
        }

        float half = Size.X * 0.5f;
        float middle = Size.Y * 0.5f;
        float tip = middle - (half * _trend);
        float foot = middle + (half * _trend);
        DrawColoredPolygon([new Vector2(half, tip), new Vector2(Size.X, foot), new Vector2(0f, foot)], _isOnRow ? UiTheme.OnRow : _trend > 0 ? UiTheme.Good : UiTheme.Alarm);
    }
}
