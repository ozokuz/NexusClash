using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>A slider that shows the keyboard is on it as every other control does. Godot's own only lights up its handle, as it does under the mouse.</summary>
public sealed partial class UiSlider : HSlider
{
    private const float Room = 3f;

    public override void _Draw()
    {
        if (HasFocus(ignoreHiddenFocus: true))
        {
            DrawStyleBox(GetThemeStylebox("focus"), new Rect2(Vector2.Zero, Size).Grow(Room));
        }
    }
}
