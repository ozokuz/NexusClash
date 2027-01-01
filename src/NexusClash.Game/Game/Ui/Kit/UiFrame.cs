using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// A StyleBox that says how much room is round what it holds and which surface it is made of, such as "panel" or "button". How that surface looks
/// is up to the <see cref="UiLook"/> shown now, so a look changes no size.
/// </summary>
[Tool]
[GlobalClass]
public sealed partial class UiFrame : StyleBox
{
    /// <summary>The name of a <see cref="UiPaint"/> of every look.</summary>
    [Export] public string Surface { get; set; } = string.Empty;

    [Export] public UiFrameState State { get; set; }

    /// <summary>What it is filled with, about half way down.</summary>
    public Color Colour => Paint.FillIn(State, UiLook.Shown);

    /// <summary>Whether it draws anything.</summary>
    public bool IsSeen => Paint.IsSeen;

    private UiPaint Paint => UiLook.Shown.PaintOf(Surface, State);

    public override void _Draw(Rid toCanvasItem, Rect2 rect)
    {
        UiPaint paint = Paint;
        if (paint.IsGlass && GetCurrentItemDrawn() is { } host)
        {
            UiGlass.PutBehind(host, rect);
        }

        paint.Draw(toCanvasItem, rect, State, UiLook.Shown, ScreenScale);
    }

    private float ScreenScale => GetCurrentItemDrawn() is { } item && item.GetViewportTransform().Scale.X is > 0f and float scale ? scale : 1f;
}
