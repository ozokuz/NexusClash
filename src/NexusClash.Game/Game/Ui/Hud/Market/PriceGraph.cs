using System.Collections.Generic;
using Godot;
using NexusClash.Simulation.Economy;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Market;

/// <summary>A Good's past prices and its price now as one line, the lowest at the bottom, the highest at the top.</summary>
public sealed partial class PriceGraph : Control
{
    private const float LineWidth = 1.5f;

    /// <summary>What stays free above and below it, so that the lines of two rows never touch.</summary>
    private const float Margin = 3f;

    /// <summary>The least a price must have moved, as a share of it, to fill the whole height. A calm price stays a flat line.</summary>
    private const float FullHeightShare = 0.1f;

    private IReadOnlyList<Credits> _history = [];
    private Credits _now;
    private int _places = 1;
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

    /// <summary>Shows <paramref name="history"/>, oldest first and right-aligned in <paramref name="places"/> places, then <paramref name="now"/>.</summary>
    public void ShowPrices(IReadOnlyList<Credits> history, Credits now, int places)
    {
        if (ReferenceEquals(history, _history) && now == _now && places == _places)
        {
            return;
        }

        (_history, _now, _places) = (history, now, Mathf.Max(places, 1));
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_history.Count == 0)
        {
            return;
        }

        float low = _now.Hundredths;
        float high = low;
        foreach (Credits price in _history)
        {
            low = Mathf.Min(low, price.Hundredths);
            high = Mathf.Max(high, price.Hundredths);
        }

        float middle = (low + high) * 0.5f;
        float range = Mathf.Max(high - low, middle * FullHeightShare);
        var points = new Vector2[_history.Count + 1];
        for (int i = 0; i < points.Length; i++)
        {
            float price = i < _history.Count ? _history[i].Hundredths : _now.Hundredths;
            float x = Size.X * (1f - ((points.Length - 1 - i) / (float)_places));
            points[i] = new Vector2(x, (Size.Y * 0.5f) - ((price - middle) / range * (Size.Y - LineWidth - (2f * Margin))));
        }

        DrawPolyline(points, _isOnRow ? UiTheme.OnRow : UiTheme.TextLight, LineWidth, antialiased: true);
    }
}
