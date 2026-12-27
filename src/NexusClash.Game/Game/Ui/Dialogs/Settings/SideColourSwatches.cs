using Godot;
using NexusClash.Match;

namespace NexusClash.Ui.Dialogs.Settings;

/// <summary>The colours of the Sides beside each other, as they are now.</summary>
public sealed partial class SideColourSwatches : Control
{
    private const float Gap = 3f;

    public override void _EnterTree() => SidePaletteResource.Default.ColoursChanged += QueueRedraw;

    public override void _ExitTree() => SidePaletteResource.Default.ColoursChanged -= QueueRedraw;

    public override void _Draw()
    {
        SideLookDefinition[] sides = SidePaletteResource.Default.Sides;
        float width = (Size.X - (Gap * (sides.Length - 1))) / sides.Length;
        for (int i = 0; i < sides.Length; i++)
        {
            DrawRect(new Rect2(i * (width + Gap), 0f, width, Size.Y), sides[i].Colour);
        }
    }
}
