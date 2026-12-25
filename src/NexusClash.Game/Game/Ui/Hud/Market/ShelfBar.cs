using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Market;

/// <summary>How full a Shelf is, with a mark at its normal amount, where the Good has its usual price. A nearly empty one is red.</summary>
public sealed partial class ShelfBar : Control
{
    private const float FullShare = 1.6f;
    private const float LowShare = 0.25f;
    private const float BarHeight = 7f;
    private const float MarkWidth = 2f;
    private const float TrackAlpha = 0.15f;
    private const float FillAlpha = 0.75f;

    private int _shelf;
    private int _normal = 1;

    public void ShowShelf(int shelf, int normal)
    {
        if (shelf == _shelf && normal == _normal)
        {
            return;
        }

        (_shelf, _normal) = (shelf, Mathf.Max(normal, 1));
        QueueRedraw();
    }

    public override void _Draw()
    {
        float share = _shelf / (float)_normal;
        float top = Mathf.Round((Size.Y - BarHeight) * 0.5f);
        Color fill = share <= LowShare ? UiTheme.Red : new Color(UiTheme.TextMuted, FillAlpha);
        DrawRect(new Rect2(0f, top, Size.X, BarHeight), new Color(UiTheme.TextMuted, TrackAlpha));
        DrawRect(new Rect2(0f, top, Size.X * Mathf.Min(share / FullShare, 1f), BarHeight), fill);
        DrawRect(new Rect2(Mathf.Round(Size.X / FullShare), top - 3f, MarkWidth, BarHeight + 6f), UiTheme.Amber);
    }
}
