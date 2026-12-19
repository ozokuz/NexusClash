using System;
using Godot;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// The brief tint a Match setup row shows on the Guest when the Host changes it. The row calls
/// <see cref="Process"/> each frame; the tint fades back to white over <see cref="Seconds"/>.
/// </summary>
internal sealed class RowHighlight
{
    /// <summary>How long a highlight lasts.</summary>
    public const double Seconds = 1.2;

    private static readonly Color tint = new(1.35f, 1.25f, 0.8f);
    private double remaining;

    public bool IsActive => remaining > 0;

    public void Start(CanvasItem row)
    {
        remaining = Seconds;
        row.Modulate = tint;
    }

    public void Clear(CanvasItem row)
    {
        remaining = 0;
        row.Modulate = Colors.White;
    }

    public void Process(CanvasItem row, double delta)
    {
        if (remaining <= 0)
        {
            return;
        }

        remaining = Math.Max(0, remaining - delta);
        row.Modulate = Colors.White.Lerp(tint, (float)(remaining / Seconds));
    }
}
