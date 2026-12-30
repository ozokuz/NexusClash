using System;
using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// The brief tint a Match setup row shows on the Guest when the Host changes it. The row calls
/// <see cref="Process"/> each frame; the tint fades back to white over <see cref="Seconds"/>.
/// </summary>
internal sealed class RowHighlight
{
    /// <summary>How long a highlight lasts.</summary>
    public const double Seconds = 1.2;

    private const float Strength = 1.4f;

    /// <summary>Brighter than the row itself, in the colour of what wants attention.</summary>
    private static Color _tint => new(UiTheme.Attention.R * Strength, UiTheme.Attention.G * Strength, UiTheme.Attention.B * Strength);

    private double _remaining;

    public bool IsActive => _remaining > 0;

    public void Start(CanvasItem row)
    {
        _remaining = Seconds;
        row.Modulate = _tint;
    }

    public void Clear(CanvasItem row)
    {
        _remaining = 0;
        row.Modulate = Colors.White;
    }

    public void Process(CanvasItem row, double delta)
    {
        if (_remaining <= 0)
        {
            return;
        }

        _remaining = Math.Max(0, _remaining - delta);
        row.Modulate = Colors.White.Lerp(_tint, (float)(_remaining / Seconds));
    }
}
